using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace VPNConnect.Core
{
    /// <summary>
    /// Everything needed to move VPN Connect to another device. Shared by the Windows, macOS, and Android apps,
    /// so a .vpnc file exported on one opens on the others. See docs/vpnc-format.md.
    /// </summary>
    [DataContract]
    public sealed class BackupData
    {
        [DataMember(Name = "app", Order = 0)] public string App = "VPN Connect";
        [DataMember(Name = "exportedFrom", Order = 1)] public string ExportedFrom = "";
        [DataMember(Name = "exportedAt", Order = 2)] public string ExportedAt = "";
        [DataMember(Name = "server", Order = 3)] public BackupServer Server = new BackupServer();
        [DataMember(Name = "account", Order = 4)] public BackupAccount Account = new BackupAccount();
        [DataMember(Name = "profile", Order = 5, EmitDefaultValue = true)] public BackupProfile Profile;
        [DataMember(Name = "preferences", Order = 6)] public BackupPreferences Preferences = new BackupPreferences();
    }

    [DataContract]
    public sealed class BackupServer
    {
        [DataMember(Name = "host", Order = 0)] public string Host = "";
        [DataMember(Name = "port", Order = 1)] public string Port = "";
        [DataMember(Name = "proto", Order = 2)] public string Proto = "tcp-client";
    }

    [DataContract]
    public sealed class BackupAccount
    {
        [DataMember(Name = "username", Order = 0)] public string Username = "";
        [DataMember(Name = "password", Order = 1)] public string Password = "";
        [DataMember(Name = "totpSeed", Order = 2)] public string TotpSeed = "";
        /// <summary>Friendly profile name and accent, optional; importers keep their own when absent.</summary>
        [DataMember(Name = "displayName", Order = 3, EmitDefaultValue = false)] public string DisplayName = "";
        [DataMember(Name = "accent", Order = 4, EmitDefaultValue = false)] public string Accent = "";
    }

    [DataContract]
    public sealed class BackupProfile
    {
        [DataMember(Name = "name", Order = 0)] public string Name = "";
        [DataMember(Name = "content", Order = 1)] public string Content = "";
    }

    [DataContract]
    public sealed class BackupPreferences
    {
        [DataMember(Name = "autoConnect", Order = 0)] public bool AutoConnect;
        [DataMember(Name = "autoReconnect", Order = 1)] public bool AutoReconnect = true;
        [DataMember(Name = "theme", Order = 2)] public string Theme = "system";
        [DataMember(Name = "language", Order = 3)] public string Language = "en";
    }

    public sealed class BackupException : Exception
    {
        public readonly bool WrongPassword;
        public BackupException(string message, bool wrongPassword = false) : base(message) { WrongPassword = wrongPassword; }
    }

    /// <summary>
    /// The .vpnc file: JSON envelope around the encrypted BackupData JSON. Key = PBKDF2-HMAC-SHA256(passphrase, salt,
    /// iterations, 64 bytes); first half encrypts with AES-256-CBC (PKCS7), second half authenticates with
    /// HMAC-SHA256 over "vpnc1" + salt + iv + ciphertext. Chosen because every platform has these built in.
    /// </summary>
    public static class Backup
    {
        public const string Extension = ".vpnc";
        public const int DefaultIterations = 150000;
        public const int MinPassphrase = 8;
        static readonly byte[] MacLabel = Encoding.ASCII.GetBytes("vpnc1");

#pragma warning disable 0649 // Filled in by the JSON serializer.
        [DataContract]
        sealed class Envelope
        {
            [DataMember(Name = "format", Order = 0)] public string Format = "vpnc";
            [DataMember(Name = "version", Order = 1)] public int Version = 1;
            [DataMember(Name = "kdf", Order = 2)] public Kdf Kdf = new Kdf();
            [DataMember(Name = "cipher", Order = 3)] public Cipher Cipher = new Cipher();
            [DataMember(Name = "data", Order = 4)] public string Data = "";
        }

        [DataContract]
        sealed class Kdf
        {
            [DataMember(Name = "name", Order = 0)] public string Name = "PBKDF2-HMAC-SHA256";
            [DataMember(Name = "iterations", Order = 1)] public int Iterations;
            [DataMember(Name = "salt", Order = 2)] public string Salt = "";
        }

        [DataContract]
        sealed class Cipher
        {
            [DataMember(Name = "name", Order = 0)] public string Name = "AES-256-CBC+HMAC-SHA256";
            [DataMember(Name = "iv", Order = 1)] public string Iv = "";
            [DataMember(Name = "mac", Order = 2)] public string Mac = "";
        }
#pragma warning restore 0649

        public static string Encrypt(BackupData data, string passphrase, int iterations = DefaultIterations, byte[] salt = null, byte[] iv = null)
        {
            if (passphrase == null || passphrase.Length < MinPassphrase) throw new ArgumentException("passphrase");
            salt = salt ?? Random(16);
            iv = iv ?? Random(16);
            var key = Pbkdf2Sha256(Encoding.UTF8.GetBytes(passphrase), salt, iterations, 64);
            byte[] cipher;
            using (var aes = Aes.Create())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key.Take(32).ToArray();
                aes.IV = iv;
                var plain = Encoding.UTF8.GetBytes(ToJson(data));
                using (var encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
            }
            var mac = Mac(key.Skip(32).ToArray(), salt, iv, cipher);
            var envelope = new Envelope
            {
                Kdf = new Kdf { Iterations = iterations, Salt = Convert.ToBase64String(salt) },
                Cipher = new Cipher { Iv = Convert.ToBase64String(iv), Mac = Convert.ToBase64String(mac) },
                Data = Convert.ToBase64String(cipher),
            };
            return ToJson(envelope);
        }

        public static BackupData Decrypt(string fileText, string passphrase)
        {
            Envelope envelope;
            try { envelope = FromJson<Envelope>(fileText); }
            catch (Exception) { throw new BackupException("not a .vpnc file"); }
            if (envelope == null || envelope.Format != "vpnc") throw new BackupException("not a .vpnc file");
            if (envelope.Version != 1) throw new BackupException("unsupported version " + envelope.Version);
            if (envelope.Kdf?.Name != "PBKDF2-HMAC-SHA256" || envelope.Cipher?.Name != "AES-256-CBC+HMAC-SHA256") throw new BackupException("unsupported encryption");
            if (envelope.Kdf.Iterations < 1000 || envelope.Kdf.Iterations > 10000000) throw new BackupException("unsupported key strength");
            byte[] salt, iv, mac, cipher;
            try
            {
                salt = Convert.FromBase64String(envelope.Kdf.Salt);
                iv = Convert.FromBase64String(envelope.Cipher.Iv);
                mac = Convert.FromBase64String(envelope.Cipher.Mac);
                cipher = Convert.FromBase64String(envelope.Data);
            }
            catch (FormatException) { throw new BackupException("damaged file"); }
            if (iv.Length != 16 || mac.Length != 32 || cipher.Length == 0 || cipher.Length % 16 != 0) throw new BackupException("damaged file");
            var key = Pbkdf2Sha256(Encoding.UTF8.GetBytes(passphrase ?? ""), salt, envelope.Kdf.Iterations, 64);
            if (!FixedTimeEquals(Mac(key.Skip(32).ToArray(), salt, iv, cipher), mac)) throw new BackupException("wrong passphrase or damaged file", true);
            byte[] plain;
            using (var aes = Aes.Create())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key.Take(32).ToArray();
                aes.IV = iv;
                using (var decryptor = aes.CreateDecryptor()) plain = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
            }
            var data = FromJson<BackupData>(Encoding.UTF8.GetString(plain));
            if (data?.Server == null || data.Account == null) throw new BackupException("damaged file");
            data.Preferences = data.Preferences ?? new BackupPreferences();
            return data;
        }

        /// <summary>PBKDF2 with HMAC-SHA256 (RFC 8018); .NET Framework 4.5 only offers the SHA-1 variant.</summary>
        public static byte[] Pbkdf2Sha256(byte[] password, byte[] salt, int iterations, int length)
        {
            var output = new byte[length];
            using (var hmac = new HMACSHA256(password))
            {
                var block = new byte[salt.Length + 4];
                Buffer.BlockCopy(salt, 0, block, 0, salt.Length);
                for (int index = 1, offset = 0; offset < length; index++, offset += 32)
                {
                    block[salt.Length] = (byte)(index >> 24);
                    block[salt.Length + 1] = (byte)(index >> 16);
                    block[salt.Length + 2] = (byte)(index >> 8);
                    block[salt.Length + 3] = (byte)index;
                    var u = hmac.ComputeHash(block);
                    var t = (byte[])u.Clone();
                    for (int i = 1; i < iterations; i++)
                    {
                        u = hmac.ComputeHash(u);
                        for (int j = 0; j < t.Length; j++) t[j] ^= u[j];
                    }
                    Buffer.BlockCopy(t, 0, output, offset, Math.Min(32, length - offset));
                }
            }
            return output;
        }

        static byte[] Mac(byte[] key, byte[] salt, byte[] iv, byte[] cipher)
        {
            using (var hmac = new HMACSHA256(key))
                return hmac.ComputeHash(MacLabel.Concat(salt).Concat(iv).Concat(cipher).ToArray());
        }

        static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            var diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static byte[] Random(int length)
        {
            var bytes = new byte[length];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return bytes;
        }

        static string ToJson<T>(T value)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        static T FromJson<T>(string json)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? "")))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }
    }
}
