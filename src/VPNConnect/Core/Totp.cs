using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace VPNConnect.Core
{
    public static class Base32
    {
        const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public static byte[] Decode(string input)
        {
            if (input == null) return null;
            var output = new List<byte>();
            ulong bits = 0;
            int count = 0;
            foreach (var ch in input.ToUpperInvariant())
            {
                if (char.IsWhiteSpace(ch) || ch == '=') continue;
                int v = Alphabet.IndexOf(ch);
                if (v < 0) return null;
                bits = (bits << 5) | (uint)v;
                count += 5;
                if (count >= 8)
                {
                    count -= 8;
                    output.Add((byte)((bits >> count) & 0xFF));
                }
            }
            return output.ToArray();
        }
    }

    public static class Totp
    {
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static long Now() => (long)(DateTime.UtcNow - Epoch).TotalSeconds;

        public static string Code(string seed) => Code(seed, Now());

        public static string Code(string seed, long unixSecs)
        {
            var key = Base32.Decode(seed);
            if (key == null || key.Length == 0) return null;
            long counter = unixSecs / 30;
            var message = new byte[8];
            for (int i = 7; i >= 0; i--)
            {
                message[i] = (byte)(counter & 0xFF);
                counter >>= 8;
            }
            byte[] digest;
            using (var hmac = new HMACSHA1(key)) digest = hmac.ComputeHash(message);
            int offset = digest[19] & 0x0F;
            int raw = ((digest[offset] & 0x7F) << 24) | (digest[offset + 1] << 16) | (digest[offset + 2] << 8) | digest[offset + 3];
            return (raw % 1000000).ToString("D6");
        }

        public static int SecondsRemaining(long unixSecs) => 30 - (int)(unixSecs % 30);

        /// <summary>OpenVPN static-challenge response: the server splits password and OTP back out of this.</summary>
        public static string Scrv1Password(string password, string otp) =>
            "SCRV1:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(password)) + ":" + Convert.ToBase64String(Encoding.UTF8.GetBytes(otp));
    }
}
