using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CsvBatch.Core
{
    /// <summary>
    /// Offline shareware license: payload "MozaCSVBatch|1|PERPETUAL|&lt;buyer&gt;"
    /// signed with RSA-SHA256 (PKCS#1 v1.5). The app embeds only the public key;
    /// the private key never ships with the product.
    /// License text format: base64url(payload) + "." + base64url(signature)
    /// </summary>
    public static class LicenseCore
    {
        public const string Product = "MozaCSVBatch";
        public const int TrialRowLimit = 1000;
        public const decimal PriceUsd = 4.99m;

        public static string Base64UrlEncode(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static byte[] Base64UrlDecode(string text)
        {
            string s = (text ?? "").Trim().Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }
            return Convert.FromBase64String(s);
        }

        public static string MakePayload(string buyer)
        {
            string clean = (buyer ?? "Licensed user").Replace('|', '/').Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length == 0) clean = "Licensed user";
            return Product + "|1|PERPETUAL|" + clean;
        }

        public static string SignLicense(string payload, string privateKeyXml)
        {
            using var rsa = RSA.Create();
            rsa.FromXmlString(privateKeyXml);
            byte[] sig = rsa.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return Base64UrlEncode(Encoding.UTF8.GetBytes(payload)) + "." + Base64UrlEncode(sig);
        }

        public sealed class Result
        {
            public bool Valid { get; set; }
            public string Buyer { get; set; } = "";
            public string Error { get; set; } = "";
        }

        public static Result VerifyLicense(string? licenseText, string publicKeyXml)
        {
            var result = new Result();
            try
            {
                string text = (licenseText ?? "").Trim();
                // Allow pasted keys wrapped in whitespace or split lines.
                text = string.Concat(text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
                var parts = text.Split('.');
                if (parts.Length != 2) { result.Error = "This does not look like a Moza CSVBatch license key."; return result; }
                byte[] payloadBytes = Base64UrlDecode(parts[0]);
                byte[] sig = Base64UrlDecode(parts[1]);
                string payload = Encoding.UTF8.GetString(payloadBytes);
                using var rsa = RSA.Create();
                rsa.FromXmlString(publicKeyXml);
                bool ok = rsa.VerifyData(payloadBytes, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                if (!ok) { result.Error = "License signature check failed: this key was not issued for Moza CSVBatch."; return result; }
                var fields = payload.Split('|');
                if (fields.Length < 4 || fields[0] != Product || fields[1] != "1" || fields[2] != "PERPETUAL")
                {
                    result.Error = "License is for a different product or version.";
                    return result;
                }
                result.Valid = true;
                result.Buyer = string.Join("|", fields.Skip(3));
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "Could not read this license key (" + ex.GetType().Name + "). Paste the complete key again.";
                return result;
            }
        }
    }
}
