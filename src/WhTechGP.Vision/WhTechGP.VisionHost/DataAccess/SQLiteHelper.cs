using EventMgrLib;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.Common;
using System.Data.SQLite;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using VM.Start.Common;
using VM.Start.Common.Helper;
using VM.Start.Events;

namespace VM.Start.DataAccess
{
    /// <summary>
    /// SQLite数据库帮助类
    /// </summary>
    public class SQLiteHelper
    {
        private static SQLiteHelper _instance;
        private static readonly object _lockObj = new object();
        private SQLiteConnection _connection;
        private SQLiteCommand _command;
        private DbDataReader _dataReader;

        public static SQLiteHelper Ins
        {
            get
            {
                //最外层判断防止已经初始化过后，再次访问对象时依旧会造成lock的调用避免性能损耗。
                if (_instance == null)
                {
                    lock (_lockObj)
                    {
                        if (_instance == null)
                        {
                            _instance = new SQLiteHelper();
                        }
                    }
                }
                return _instance;
            }
        }

        private SQLiteHelper()
        {
            EventMgr.Ins.GetEvent<SoftwareExitEvent>().Subscribe(CloseConnection);
        }

        public void Init()
        {
            try
            {
                _connection = new SQLiteConnection($"data source={FilePaths.ConfigFilePath}VMDatabase.db");
                _connection.Open();
            }
            catch (Exception e)
            {
            }
        }
        public DataTable GetQueryDatas(string queryString)
        {
            DataTable dataTable = new DataTable();
            try
            {
                SQLiteDataAdapter Adapter = new SQLiteDataAdapter(queryString, _connection);
                Adapter.Fill(dataTable);
            }
            catch (Exception e)
            {
            }
            return dataTable;
        }
        /// <summary>
        /// 执行Sql命令
        /// </summary>
        /// <returns>The query.</returns>
        /// <param name="queryString">Sql命令字符串</param>
        public Task<DbDataReader> ExecuteQuery(string queryString)
            => ExecuteQuery(queryString, Array.Empty<SQLiteParameter>());

        /// <summary>
        /// 参数化执行：值永远走 SQLiteParameter，不允许拼进 SQL 文本。
        /// </summary>
        public async Task<DbDataReader> ExecuteQuery(string queryString, params SQLiteParameter[] parameters)
        {
            try
            {
                // 同一连接不允许并存两个未读完的 DataReader；新查询前先释放旧的
                if (_dataReader != null && !_dataReader.IsClosed) _dataReader.Close();
                _dataReader = null;

                _command = _connection.CreateCommand();
                _command.CommandText = queryString;
                if (parameters != null && parameters.Length > 0)
                    foreach (var p in parameters) _command.Parameters.Add(p);
                _dataReader = await _command.ExecuteReaderAsync();
            }
            catch (Exception e)
            {
                System.Diagnostics.Debug.WriteLine("SQLite query failed: " + e.Message);
            }
            return _dataReader;
        }

        /// <summary>表名/列名来自代码，仍需白名单校验：标识符无法参数化，转义挡不住注入。</summary>
        private static string Ident(string name)
        {
            if (string.IsNullOrWhiteSpace(name)
                || !Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$"))
                throw new ArgumentException($"非法 SQL 标识符：{name}", nameof(name));
            return "\"" + name + "\"";
        }

        private static string Op(string operation)
            => operation switch
            {
                "=" => "=", "==" => "=", "<" => "<", ">" => ">",
                "<=" => "<=", ">=" => ">=", "<>" => "<>", "!=" => "<>",
                "LIKE" => "LIKE", "like" => "LIKE",
                _ => throw new ArgumentException($"非法 SQL 运算符：{operation}", nameof(operation)),
            };

        private static SQLiteParameter P(string name, string? value)
            => new SQLiteParameter("@" + name, (object?)value ?? DBNull.Value);

        /// <summary>
        /// 关闭数据库连接
        /// </summary>
        public void CloseConnection()
        {
            //销毁Commend
            if (_command != null)
            {
                _command.Cancel();
            }
            _command = null;
            //销毁Reader
            if (_dataReader != null)
            {
                _dataReader.Close();
            }
            _dataReader = null;
            //销毁Connection
            if (_connection != null)
            {
                _connection.Close();
            }
            _connection = null;
        }

        /// <summary>
        /// 读取整张数据表
        /// </summary>
        /// <returns>The full table.</returns>
        /// <param name="tableName">数据表名称</param>
        public async Task<DbDataReader> ReadFullTable(string tableName)
        {
            return await ExecuteQuery($"SELECT * FROM {Ident(tableName)}");
        }

        public async Task InsertValueRange(string tableName, List<string[]> values)
        {
            var transaction = _connection.BeginTransaction();
            foreach (var value in values)
            {
                await InsertValues(tableName, value);
            }
            transaction.Commit();
        }

        /// <summary>
        /// 向指定数据表中插入数据
        /// </summary>
        /// <returns>The values.</returns>
        /// <param name="tableName">数据表名称</param>
        /// <param name="values">插入的数值</param>
        public async Task<DbDataReader> InsertValues(string tableName, string[] values)
        {
            try
            {
                // 通过 PRAGMA 读字段数，避免为取列数先开一个 DataReader 再在同一连接上执行 INSERT
                var schema = GetQueryDatas("PRAGMA table_info(" + Ident(tableName) + ")");
                if (values.Length != schema.Rows.Count)
                    throw new SQLiteException("values.Length!=fieldCount");

                var names = Enumerable.Range(0, values.Length).Select(i => "v" + i).ToArray();
                var sql = "INSERT INTO " + Ident(tableName) + " VALUES (" +
                          string.Join(", ", names.Select(n => "@" + n)) + ")";
                var ps = values.Select((v, i) => P(names[i], v)).ToArray();
                return await ExecuteQuery(sql, ps);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("SQLite insert failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// 更新指定数据表内的数据
        /// </summary>
        /// <returns>The values.</returns>
        /// <param name="tableName">数据表名称</param>
        /// <param name="colNames">字段名</param>
        /// <param name="colValues">字段名对应的数据</param>
        /// <param name="key">关键字</param>
        /// <param name="value">关键字对应的值</param>
        /// <param name="operation">运算符：=,<,>,...，默认“=”</param>
        public async Task<DbDataReader> UpdateValues(string tableName, string[] colNames, string[] colValues, string key, string value, string operation = "=")
        {
            //当字段名称和字段数值不对应时引发异常
            if (colNames.Length != colValues.Length)
            {
                throw new SQLiteException("colNames.Length!=colValues.Length");
            }
            var ps = new List<SQLiteParameter>();
            var sets = new List<string>();
            for (int i = 0; i < colNames.Length; i++)
            {
                var pname = "set" + i;
                sets.Add($"{Ident(colNames[i])} = @{pname}");
                ps.Add(P(pname, colValues[i]));
            }
            ps.Add(P("whereValue", value));
            var sql = $"UPDATE {Ident(tableName)} SET {string.Join(", ", sets)} " +
                      $"WHERE {Ident(key)} {Op(operation)} @whereValue";
            return await ExecuteQuery(sql, ps.ToArray());
        }

        /// <summary>
        /// 删除指定数据表内的数据
        /// </summary>
        /// <returns>The values.</returns>
        /// <param name="tableName">数据表名称</param>
        /// <param name="colNames">字段名</param>
        /// <param name="colValues">字段名对应的数据</param>
        public async Task<DbDataReader> DeleteValuesOR(string tableName, string[] colNames, string[] colValues, string[] operations)
        {
            //当字段名称和字段数值不对应时引发异常
            if (colNames.Length != colValues.Length || operations.Length != colNames.Length || operations.Length != colValues.Length)
            {
                throw new SQLiteException("colNames.Length!=colValues.Length || operations.Length!=colNames.Length || operations.Length!=colValues.Length");
            }
            var ps = new List<SQLiteParameter>();
            var clauses = new List<string>();
            for (int i = 0; i < colNames.Length; i++)
            {
                var pname = "v" + i;
                clauses.Add($"{Ident(colNames[i])} {Op(operations[i])} @{pname}");
                ps.Add(P(pname, colValues[i]));
            }
            var sql = $"DELETE FROM {Ident(tableName)} WHERE ({string.Join(" OR ", clauses)})";
            return await ExecuteQuery(sql, ps.ToArray());
        }

        /// <summary>
        /// 删除指定数据表内的数据
        /// </summary>
        /// <returns>The values.</returns>
        /// <param name="tableName">数据表名称</param>
        /// <param name="colNames">字段名</param>
        /// <param name="colValues">字段名对应的数据</param>
        public async Task<DbDataReader> DeleteValuesAND(string tableName, string[] colNames, string[] colValues, string[] operations)
        {
            //当字段名称和字段数值不对应时引发异常
            if (colNames.Length != colValues.Length || operations.Length != colNames.Length || operations.Length != colValues.Length)
            {
                throw new SQLiteException("colNames.Length!=colValues.Length || operations.Length!=colNames.Length || operations.Length!=colValues.Length");
            }
            var ps = new List<SQLiteParameter>();
            var clauses = new List<string>();
            for (int i = 0; i < colNames.Length; i++)
            {
                var pname = "v" + i;
                clauses.Add($"{Ident(colNames[i])} {Op(operations[i])} @{pname}");
                ps.Add(P(pname, colValues[i]));
            }
            var sql = $"DELETE FROM {Ident(tableName)} WHERE {string.Join(" AND ", clauses)}";
            return await ExecuteQuery(sql, ps.ToArray());
        }
    }


}