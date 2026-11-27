using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace VM.Start.Common.Helper
{
    /// <summary>
    /// 流程文件（.vm）加密容器。
    /// <para>
    /// 格式：固定头 + 12 字节 nonce + 16 字节 tag + AES-GCM 密文。
    /// 密钥由机器指纹派生，因此加密后的流程拷到别的机器打不开；
    /// 同时带 GCM 认证，文件被改动会直接解密失败，不会静默加载半截流程。
    /// </para>
    /// </summary>
    public static class FlowEncryptionService
    {
        private static readonly byte[] Header = Encoding.ASCII.GetBytes("WHTECHGP-FLOW-ENC1");
        private static readonly byte[] Salt = Encoding.ASCII.GetBytes("WhTechGP.Flow.v1");
        private const int NonceSize = 12;
        private const int TagSize = 16;

        public static bool IsEncrypted(byte[] data)
        {
            if (data == null || data.Length < Header.Length) return false;
            for (int i = 0; i < Header.Length; i++)
                if (data[i] != Header[i]) return false;
            return true;
        }

        public static bool IsEncryptedFile(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName)) return false;
            try
            {
                using var fs = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var head = new byte[Header.Length];
                var read = fs.Read(head, 0, head.Length);
                if (read < Header.Length) return false;
                for (int i = 0; i < Header.Length; i++)
                    if (head[i] != Header[i]) return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static byte[] Encrypt(byte[] plain)
        {
            if (plain == null) throw new ArgumentNullException(nameof(plain));

            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var cipher = new byte[plain.Length];
            var tag = new byte[TagSize];
            using (var aes = new AesGcm(DeriveKey(), TagSize))
            {
                aes.Encrypt(nonce, plain, cipher, tag);
            }

            using var ms = new MemoryStream();
            ms.Write(Header, 0, Header.Length);
            ms.Write(nonce, 0, nonce.Length);
            ms.Write(tag, 0, tag.Length);
            ms.Write(cipher, 0, cipher.Length);
            return ms.ToArray();
        }

        public static byte[] Decrypt(byte[] encrypted)
        {
            if (encrypted == null) throw new ArgumentNullException(nameof(encrypted));
            if (!IsEncrypted(encrypted)) throw new InvalidDataException("不是 WhTechGP 加密流程文件。");

            var offset = Header.Length;
            if (encrypted.Length < offset + NonceSize + TagSize)
                throw new InvalidDataException("加密流程文件已损坏（长度不足）。");

            var nonce = new byte[NonceSize];
            var tag = new byte[TagSize];
            var cipher = new byte[encrypted.Length - offset - NonceSize - TagSize];
            Buffer.BlockCopy(encrypted, offset, nonce, 0, NonceSize);
            Buffer.BlockCopy(encrypted, offset + NonceSize, tag, 0, TagSize);
            Buffer.BlockCopy(encrypted, offset + NonceSize + TagSize, cipher, 0, cipher.Length);

            var plain = new byte[cipher.Length];
            using (var aes = new AesGcm(DeriveKey(), TagSize))
            {
                aes.Decrypt(nonce, cipher, tag, plain);
            }
            return plain;
        }

        private static byte[] DeriveKey()
        {
            using var pbkdf2 = new Rfc2898DeriveBytes(
                MachineFingerprint.Value + "|WhTechGP.Flow",
                Salt,
                12000,
                HashAlgorithmName.SHA256);
            return pbkdf2.GetBytes(32);
        }
    }
}
