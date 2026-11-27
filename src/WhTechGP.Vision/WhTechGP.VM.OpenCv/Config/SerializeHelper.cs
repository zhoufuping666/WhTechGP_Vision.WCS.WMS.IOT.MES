using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
//using System.Runtime.Serialization.Json;
#if NETFRAMEWORK
using System.Runtime.Serialization.Formatters.Soap;
#endif
using System.Runtime.Serialization.Formatters.Binary;

namespace VM.OpenCv.Config
{
    /// <summary>
    /// 历史数据兼容绑定器：程序集/命名空间改名（VM.Halcon→VM.OpenCv、HalconDotNet→OpenCvDotNet，含 H*→Cv* 类名）后，
    /// 改名前保存的二进制/Soap 数据文件里固化的还是旧类型名，反序列化时自动映射到新名。
    /// </summary>
    public class LegacyAssemblyBinder : System.Runtime.Serialization.SerializationBinder
    {
        public override Type BindToType(string assemblyName, string typeName)
        {
            bool hitAsm = assemblyName != null && assemblyName.Contains("VM.Halcon");
            bool hitType = typeName != null && (typeName.Contains("VM.Halcon") || typeName.Contains("HalconDotNet"));
            if (!hitAsm && !hitType)
            {
                return null; // 非改名类型走默认解析
            }
            // 旧程序集名两种写法：VM.Halcon 与小写 halcondotnet，均大小写不敏感替换
            string asm = assemblyName == null ? null :
                System.Text.RegularExpressions.Regex.Replace(
                    System.Text.RegularExpressions.Regex.Replace(assemblyName, "VM\\.Halcon", "VM.OpenCv"),
                    "halcondotnet", "OpenCvDotNet",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            string tn = typeName;
            bool hitHalconDotNet = tn != null && tn.Contains("HalconDotNet");
            tn = System.Text.RegularExpressions.Regex.Replace(tn ?? "", "VM\\.Halcon", "VM.OpenCv");
            tn = System.Text.RegularExpressions.Regex.Replace(tn, "halcondotnet", "OpenCvDotNet",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (hitHalconDotNet)
            {
                // HalconDotNet 里 H 开头类已改 Cv 开头（HTuple→CvTuple、HObject→CvObject 等）
                tn = System.Text.RegularExpressions.Regex.Replace(tn, @"(?<=[.,])H(?=[A-Z])", "Cv");
                // H 后接小写的三个类走显式映射（HalconException→OpenCvException 等）
                tn = tn.Replace(".HalconException", ".OpenCvException")
                       .Replace(".HalconAPI", ".OpenCvAPI")
                       .Replace(".HalconSerialization", ".OpenCvSerialization");
            }
            // 只用简单程序集名解析（忽略版本差异），按当前已加载程序集解析即可命中
            if (asm != null)
            {
                int idx = asm.IndexOf(',');
                if (idx > 0) asm = asm.Substring(0, idx);
            }
            return Type.GetType(string.Format("{0}, {1}", tn, asm), false);
        }
    }

    public class SerializeHelper
    {
        public SerializeHelper()
        { }
        #region XML序列化
        /// <summary>
        /// 文件化XML序列化
        /// </summary>
        /// <param name="obj">对象</param>
        /// <param name="filename">文件路径</param>
        public static void Save(object obj, string filename)
        {
            FileStream fs = null;
            try
            {
                fs = new FileStream(filename, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                XmlSerializer serializer = new XmlSerializer(obj.GetType());
                serializer.Serialize(fs, obj);
            }
            catch (Exception ex)
            {
                throw ex;
            }
            finally
            {
                if (fs != null) fs.Close();
            }
        }
        /// <summary>
        /// 文件化XML反序列化
        /// </summary>
        /// <param name="type">对象类型</param>
        /// <param name="filename">文件路径</param>
        public static object Load(Type type, string filename)
        {
            FileStream fs = null;
            try
            {
                fs = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                XmlSerializer serializer = new XmlSerializer(type);
                return serializer.Deserialize(fs);
            }
            catch (Exception ex)
            {
                throw ex;
            }
            finally
            {
                if (fs != null) fs.Close();
            }
        }
        /// <summary>
        /// 文本化XML序列化
        /// </summary>
        /// <param name="item">对象</param>
        public string ToXml<T>(T item)
        {
            XmlSerializer serializer = new XmlSerializer(item.GetType());
            StringBuilder sb = new StringBuilder();
            using (XmlWriter writer = XmlWriter.Create(sb))
            {
                serializer.Serialize(writer, item);
                return sb.ToString();
            }
        }
        /// <summary>
        /// 文本化XML反序列化
        /// </summary>
        /// <param name="str">字符串序列</param>
        public T FromXml<T>(string str)
        {
            XmlSerializer serializer = new XmlSerializer(typeof(T));
            using (XmlReader reader = new XmlTextReader(new StringReader(str)))
            {
                return (T)serializer.Deserialize(reader);
            }
        }
        #endregion
        #region Json序列化
        /// <summary>
        /// JsonSerializer序列化
        /// </summary>
        /// <param name="item">对象</param>
        //public string ToJson<T>(T item)
        //{
        //    DataContractJsonSerializer serializer = new DataContractJsonSerializer(item.GetType());
        //    using (MemoryStream ms = new MemoryStream())
        //    {
        //        serializer.WriteObject(ms, item);
        //        return Encoding.UTF8.GetString(ms.ToArray());
        //    }
        //}
        ///// <summary>
        ///// JsonSerializer反序列化
        ///// </summary>
        ///// <param name="str">字符串序列</param>
        //public T FromJson<T>(string str) where T : class
        //{
        //    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        //    using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(str)))
        //    {
        //        return serializer.ReadObject(ms) as T;
        //    }
        //}
        #endregion
        #region SoapFormatter序列化
        // 注意：SoapFormatter 仅 .NET Framework 提供（.NET 8 已移除，无官方替代）。
        // 全解决方案零消费点（2026-11-21 排查），net8 下保留方法签名、抛 NotSupportedException。
        /// <summary>
        /// SoapFormatter序列化
        /// </summary>
        /// <param name="item">对象</param>
        public string ToSoap<T>(T item)
        {
#if NETFRAMEWORK
            SoapFormatter formatter = new SoapFormatter();
            using (MemoryStream ms = new MemoryStream())
            {
                formatter.Serialize(ms, item);
                ms.Position = 0;
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(ms);
                return xmlDoc.InnerXml;
            }
#else
            throw new NotSupportedException("SoapFormatter 已在 .NET 8 中移除；本方法无调用点，请改用 ToBinary/ToJson。");
#endif
        }
        /// <summary>
        /// SoapFormatter反序列化
        /// </summary>
        /// <param name="str">字符串序列</param>
        public T FromSoap<T>(string str)
        {
#if NETFRAMEWORK
            XmlDocument xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(str);
            SoapFormatter formatter = new SoapFormatter();
            formatter.Binder = new LegacyAssemblyBinder();
            using (MemoryStream ms = new MemoryStream())
            {
                xmlDoc.Save(ms);
                ms.Position = 0;
                return (T)formatter.Deserialize(ms);
            }
#else
            throw new NotSupportedException("SoapFormatter 已在 .NET 8 中移除；本方法无调用点，请改用 FromBinary/FromJson。");
#endif
        }
        #endregion
        #region BinaryFormatter序列化
        /// <summary>
        /// BinaryFormatter序列化
        /// </summary>
        /// <param name="item">对象</param>
        public string ToBinary<T>(T item)
        {
            BinaryFormatter formatter = new BinaryFormatter();
            using (MemoryStream ms = new MemoryStream())
            {
                formatter.Serialize(ms, item);
                ms.Position = 0;
                byte[] bytes = ms.ToArray();
                StringBuilder sb = new StringBuilder();
                foreach (byte bt in bytes)
                {
                    sb.Append(string.Format("{0:X2}", bt));
                }
                return sb.ToString();
            }
        }
        /// <summary>
        /// BinaryFormatter反序列化
        /// </summary>
        /// <param name="str">字符串序列</param>
        public T FromBinary<T>(string str)
        {
            int intLen = str.Length / 2;
            byte[] bytes = new byte[intLen];
            for (int i = 0; i < intLen; i++)
            {
                int ibyte = Convert.ToInt32(str.Substring(i * 2, 2), 16);
                bytes[i] = (byte)ibyte;
            }
            BinaryFormatter formatter = new BinaryFormatter();
            formatter.Binder = new LegacyAssemblyBinder();
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                return (T)formatter.Deserialize(ms);
            }
        }
        #endregion
        /// <summary>
        /// 获取对象序列化的二进制版本
        /// </summary>
        /// <param name="pObj">对象实体</param>
        /// <returns>如果对象实体为Null，则返回结果为Null。</returns>
        public static byte[] GetBytes(object pObj)
        {
            if (pObj == null) { return null; }
            MemoryStream serializationStream = new MemoryStream();
            new BinaryFormatter().Serialize(serializationStream, pObj);
            serializationStream.Position = 0L;
            byte[] buffer = new byte[serializationStream.Length];
            serializationStream.Read(buffer, 0, buffer.Length);
            serializationStream.Close();
            return buffer;
        }
        /// <summary>
        /// 获取对象序列化的XmlDocument版本
        /// </summary>
        /// <param name="pObj">对象实体</param>
        /// <returns>如果对象实体为Null，则返回结果为Null。</returns>
        public static XmlDocument GetXmlDoc(object pObj)
        {
            if (pObj == null) { return null; }
            XmlSerializer serializer = new XmlSerializer(pObj.GetType());
            StringBuilder sb = new StringBuilder();
            StringWriter writer = new StringWriter(sb);
            serializer.Serialize((TextWriter)writer, pObj);
            XmlDocument document = new XmlDocument();
            document.LoadXml(sb.ToString());
            writer.Close();
            return document;
        }
        /// <summary>
        /// 从已序列化数据中(byte[])获取对象实体
        /// </summary>
        /// <typeparam name="T">要返回的数据类型</typeparam>
        /// <param name="binData">二进制数据</param>
        /// <returns>对象实体</returns>
        public static T GetObject<T>(byte[] binData)
        {
            if (binData == null) { return default(T); }
            BinaryFormatter formatter = new BinaryFormatter();
            formatter.Binder = new LegacyAssemblyBinder();
            MemoryStream serializationStream = new MemoryStream(binData);
            return (T)formatter.Deserialize(serializationStream);
        }
        /// <summary>
        /// 从已序列化数据(XmlDocument)中获取对象实体
        /// </summary>
        /// <typeparam name="T">要返回的数据类型</typeparam>
        /// <param name="xmlDoc">已序列化的文档对象</param>
        /// <returns>对象实体</returns>
        public static T GetObject<T>(XmlDocument xmlDoc)
        {
            if (xmlDoc == null) { return default(T); }
            XmlNodeReader xmlReader = new XmlNodeReader(xmlDoc.DocumentElement);
            XmlSerializer serializer = new XmlSerializer(typeof(T));
            return (T)serializer.Deserialize(xmlReader);
        }
    }
}