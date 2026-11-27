using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using System.Threading.Tasks;
using ControlzEx.Controls;
using Newtonsoft.Json;
using VM.Start.Common.Provide;

namespace VM.Start.Common.Helper
{
    public class SerializeHelp
    {
        public static T Deserialize<T>(string fileName,bool isLoadCopyFile = false)
        {
            T t = default(T);
            try
            {
                if (!File.Exists(fileName))
                {
                    File.Create(fileName).Close();
                }
                FileInfo fileInfo = new FileInfo(fileName);
                if (fileInfo.Length == 0 && isLoadCopyFile)//文件内容为空
                {
                    int startIndex = fileName.LastIndexOf(".");
                    string fileCopyName = fileName.Insert(startIndex, "_Copy");
                    if (File.Exists(fileCopyName))
                    {
                        File.Copy(fileCopyName, fileName,true);
                        return (T)JsonConvert.DeserializeObject<T>(File.ReadAllText(fileCopyName));
                    }
                    else
                    {
                        return t;
                    }
                }
                else
                {
                    return (T)JsonConvert.DeserializeObject<T>(File.ReadAllText(fileName));
                }
            }
            catch (Exception e)
            {
                return t;
            }
        }
        public static void SerializeAndSaveFile<T>(T obj, string fileName,bool isCreatCopyFile = false)
        {
            try
            {
                //当项目比较大的时候保存耗时较长，这个时候如果异常断电，那么项目文件会全部丢失，为解决此问题：先序列化一个临时项目文件，序列化成功后再移动替换原文件
                if (isCreatCopyFile)
                {
                    int startIndex = fileName.LastIndexOf(".");
                    string fileCopyName = fileName.Insert(startIndex, "_Copy");
                    File.WriteAllText(fileCopyName, JsonConvert.SerializeObject(obj));
                    File.Copy(fileCopyName,fileName,true);
                }
                else
                {
                    File.WriteAllText(fileName, JsonConvert.SerializeObject(obj));
                }
            }
            catch (Exception e)
            {
                Logger.GetExceptionMsg(e);
            }
        }
        public static T Clone<T>(T obj)
        {
            return (T)JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(obj));
        }
        public static byte[] BinSerializeToBytes<T>(T obj)
        {
            using var stream = new MemoryStream();
            var formatter = new BinaryFormatter();
            formatter.Serialize(stream, obj);
            stream.Flush();
            return stream.ToArray();
        }

        public static T BinDeserializeFromBytes<T>(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes);
            var formatter = new BinaryFormatter();
            formatter.Binder = new VM.OpenCv.Config.LegacyAssemblyBinder();
            return (T)formatter.Deserialize(stream);
        }

        public static void BinSerializeAndSaveFile<T>(T obj, string fileName)
        {
            try
            {
                File.WriteAllBytes(fileName, BinSerializeToBytes(obj));
            }
            catch (Exception e)
            {
                Logger.GetExceptionMsg(e);
            }
        }

        public static T BinDeserialize<T>(string fileName)
        {
            T t = default(T);
            try
            {
                using (FileStream stream = new FileStream(fileName, FileMode.Open))
                {
                    BinaryFormatter formatter = new BinaryFormatter();
                    formatter.Binder = new VM.OpenCv.Config.LegacyAssemblyBinder();
                    return (T)formatter.Deserialize(stream);
                }
            }
            catch (Exception e)
            {
                Logger.GetExceptionMsg(e);
                return t;
            }
        }

    }
}