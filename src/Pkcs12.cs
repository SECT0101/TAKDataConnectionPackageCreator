// PKCS#12 (.p12) checks: password verification through the file's MAC (works on every
// Windows version, whatever encryption the file uses) and certificate details/expiry.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Tdcpc
{
    public enum PasswordResult { Ok, Wrong, CannotVerify }

    public sealed class CertCheck
    {
        public PasswordResult Password;
        public string Subject;          // CN of the main certificate
        public DateTime? NotAfter;      // expiry of the main certificate
        public DateTime? EarliestNotAfter; // earliest expiry of any cert in the file
        public bool ModernEncryption;   // PBES2/AES - older Windows cannot open it
        public string Note;             // extra detail for the user

        public string Summary()
        {
            var sb = new StringBuilder();
            switch (Password)
            {
                case PasswordResult.Ok: sb.Append("Password OK"); break;
                case PasswordResult.Wrong: sb.Append("WRONG PASSWORD"); break;
                default: sb.Append("Password not checked"); break;
            }
            if (NotAfter.HasValue)
            {
                DateTime exp = (EarliestNotAfter ?? NotAfter).Value;
                int days = (int)Math.Floor((exp - DateTime.Now).TotalDays);
                sb.Append(" | expires ").Append(exp.ToString("yyyy-MM-dd"));
                if (days < 0) sb.Append(" - EXPIRED");
                else if (days <= 30) sb.Append(" - expires in " + days + " day" + (days == 1 ? "" : "s"));
            }
            if (!string.IsNullOrEmpty(Note)) sb.Append(" | ").Append(Note);
            return sb.ToString();
        }

        public bool IsProblem
        {
            get
            {
                if (Password == PasswordResult.Wrong) return true;
                if (NotAfter.HasValue && (EarliestNotAfter ?? NotAfter).Value < DateTime.Now.AddDays(30)) return true;
                return false;
            }
        }
    }

    public static class Pkcs12
    {
        public static CertCheck Check(string path, string password)
        {
            var result = new CertCheck { Password = PasswordResult.CannotVerify };
            byte[] pfx;
            try { pfx = File.ReadAllBytes(path); }
            catch (Exception ex) { result.Note = "cannot read file: " + ex.Message; return result; }

            result.ModernEncryption = ContainsOid(pfx, "1.2.840.113549.1.5.13");
            try { result.Password = VerifyMac(pfx, password ?? ""); }
            catch (Exception) { result.Password = PasswordResult.CannotVerify; result.Note = "not a valid .p12 file"; return result; }

            if (result.Password == PasswordResult.Wrong) return result;

            try
            {
                var col = new X509Certificate2Collection();
                col.Import(pfx, password ?? "", X509KeyStorageFlags.UserKeySet);
                X509Certificate2 main = null;
                foreach (X509Certificate2 c in col) if (c.HasPrivateKey) { main = c; break; }
                if (main == null) foreach (X509Certificate2 c in col) if (!IsCa(c)) { main = c; break; }
                if (main == null && col.Count > 0) main = col[0];
                if (main != null)
                {
                    result.Subject = main.GetNameInfo(X509NameType.SimpleName, false);
                    result.NotAfter = main.NotAfter;
                }
                foreach (X509Certificate2 c in col)
                    if (!result.EarliestNotAfter.HasValue || c.NotAfter < result.EarliestNotAfter.Value)
                        result.EarliestNotAfter = c.NotAfter;
                foreach (X509Certificate2 c in col) c.Reset();
            }
            catch (CryptographicException)
            {
                // Older Windows cannot open AES (PBES2) files: decrypt the certificate bags ourselves.
                List<X509Certificate2> certs = null;
                try { certs = ReadCertificates(pfx, password ?? ""); } catch (Exception) { }
                if (certs != null && certs.Count > 0)
                {
                    X509Certificate2 main = certs.Find(c => !IsCa(c)) ?? certs[0];
                    result.Subject = main.GetNameInfo(X509NameType.SimpleName, false);
                    result.NotAfter = main.NotAfter;
                    foreach (var c in certs)
                        if (!result.EarliestNotAfter.HasValue || c.NotAfter < result.EarliestNotAfter.Value)
                            result.EarliestNotAfter = c.NotAfter;
                }
                else if (result.Password == PasswordResult.CannotVerify)
                    result.Password = PasswordResult.Wrong;
                else
                    result.Note = "could not read the certificate details";
            }
            return result;
        }

        // ---------------- certificate bags (for AES files on older Windows) ----------------

        public static List<X509Certificate2> ReadCertificates(byte[] pfx, string password)
        {
            var certs = new List<X509Certificate2>();
            var root = Der.Parse(pfx, 0).Children(pfx);
            var ci = root[1].Children(pfx);
            byte[] authSafe = Der.Octets(pfx, ci[1].Children(pfx)[0]);
            foreach (var info in Der.Parse(authSafe, 0).Children(authSafe))
            {
                var parts = info.Children(authSafe);
                string type = Der.Oid(authSafe, parts[0]);
                byte[] safeContents = null;
                if (type == "1.2.840.113549.1.7.1")
                    safeContents = Der.Octets(authSafe, parts[1].Children(authSafe)[0]);
                else if (type == "1.2.840.113549.1.7.6")
                {
                    var encData = parts[1].Children(authSafe)[0].Children(authSafe);   // EncryptedData
                    var eci = encData[1].Children(authSafe);                            // EncryptedContentInfo
                    var alg = eci[1];
                    byte[] cipher = Der.Octets(authSafe, eci[2]);
                    safeContents = Decrypt(authSafe, alg, cipher, password);
                }
                if (safeContents == null) continue;
                foreach (var bag in Der.Parse(safeContents, 0).Children(safeContents))
                {
                    var b = bag.Children(safeContents);
                    if (Der.Oid(safeContents, b[0]) != "1.2.840.113549.1.12.10.1.3") continue;   // certBag
                    var certBag = b[1].Children(safeContents)[0].Children(safeContents);
                    byte[] der = Der.Octets(safeContents, certBag[1].Children(safeContents)[0]);
                    certs.Add(new X509Certificate2(der));
                }
            }
            return certs;
        }

        static byte[] Decrypt(byte[] buf, Der alg, byte[] cipher, string password)
        {
            var a = alg.Children(buf);
            string oid = Der.Oid(buf, a[0]);
            if (oid == "1.2.840.113549.1.5.13")   // PBES2
            {
                var p = a[1].Children(buf);
                var kdf = p[0].Children(buf);
                if (Der.Oid(buf, kdf[0]) != "1.2.840.113549.1.5.12") return null;   // PBKDF2 only
                var kp = kdf[1].Children(buf);
                byte[] salt = Der.Octets(buf, kp[0]);
                int iter = (int)Der.Integer(buf, kp[1]);
                string prf = "1.2.840.113549.2.7";
                for (int i = 2; i < kp.Count; i++)
                    if (kp[i].Tag == 0x30) prf = Der.Oid(buf, kp[i].Children(buf)[0]);
                var enc = p[1].Children(buf);
                string encOid = Der.Oid(buf, enc[0]);
                byte[] iv = Der.Octets(buf, enc[1]);
                int keyLen;
                switch (encOid)
                {
                    case "2.16.840.1.101.3.4.1.2": keyLen = 16; break;
                    case "2.16.840.1.101.3.4.1.22": keyLen = 24; break;
                    case "2.16.840.1.101.3.4.1.42": keyLen = 32; break;
                    default: return null;
                }
                Func<byte[], HMAC> mac;
                switch (prf)
                {
                    case "1.2.840.113549.2.7": mac = k => new HMACSHA1(k); break;
                    case "1.2.840.113549.2.9": mac = k => new HMACSHA256(k); break;
                    case "1.2.840.113549.2.10": mac = k => new HMACSHA384(k); break;
                    case "1.2.840.113549.2.11": mac = k => new HMACSHA512(k); break;
                    default: return null;
                }
                byte[] key = Pbkdf2(mac, Encoding.UTF8.GetBytes(password), salt, iter, keyLen);
                using (var aes = new AesManaged { Key = key, IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 })
                using (var d = aes.CreateDecryptor())
                    return d.TransformFinalBlock(cipher, 0, cipher.Length);
            }
            if (oid == "1.2.840.113549.1.12.1.3")   // pbeWithSHAAnd3-KeyTripleDES-CBC
            {
                var p = a[1].Children(buf);
                byte[] salt = Der.Octets(buf, p[0]);
                int iter = (int)Der.Integer(buf, p[1]);
                byte[] key = Pkcs12Kdf(() => new SHA1Managed(), 20, 64, BmpWithNul(password), salt, iter, 1, 24);
                byte[] iv = Pkcs12Kdf(() => new SHA1Managed(), 20, 64, BmpWithNul(password), salt, iter, 2, 8);
                using (var des = new TripleDESCryptoServiceProvider { Key = key, IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 })
                using (var d = des.CreateDecryptor())
                    return d.TransformFinalBlock(cipher, 0, cipher.Length);
            }
            return null;
        }

        static byte[] BmpWithNul(string password)
        {
            byte[] bmp = Encoding.BigEndianUnicode.GetBytes(password);
            byte[] r = new byte[bmp.Length + 2];
            Array.Copy(bmp, r, bmp.Length);
            return r;
        }

        static byte[] Pbkdf2(Func<byte[], HMAC> macFactory, byte[] password, byte[] salt, int iterations, int length)
        {
            byte[] result = new byte[length];
            using (HMAC h = macFactory(password))
            {
                int hLen = h.HashSize / 8;
                int blocks = (length + hLen - 1) / hLen;
                for (int i = 1; i <= blocks; i++)
                {
                    byte[] s = new byte[salt.Length + 4];
                    Array.Copy(salt, s, salt.Length);
                    s[salt.Length] = (byte)(i >> 24); s[salt.Length + 1] = (byte)(i >> 16);
                    s[salt.Length + 2] = (byte)(i >> 8); s[salt.Length + 3] = (byte)i;
                    byte[] u = h.ComputeHash(s);
                    byte[] t = (byte[])u.Clone();
                    for (int r = 1; r < iterations; r++)
                    {
                        u = h.ComputeHash(u);
                        for (int k = 0; k < t.Length; k++) t[k] ^= u[k];
                    }
                    Array.Copy(t, 0, result, (i - 1) * hLen, Math.Min(hLen, length - (i - 1) * hLen));
                }
            }
            return result;
        }

        static bool IsCa(X509Certificate2 c)
        {
            foreach (X509Extension ext in c.Extensions)
            {
                var bc = ext as X509BasicConstraintsExtension;
                if (bc != null) return bc.CertificateAuthority;
            }
            return c.Subject == c.Issuer;
        }

        // ---------------- MAC verification (RFC 7292) ----------------

        static PasswordResult VerifyMac(byte[] pfx, string password)
        {
            var root = Der.Parse(pfx, 0);
            var kids = root.Children(pfx);
            if (kids.Count < 2) throw new InvalidDataException();
            if (kids.Count < 3) return PasswordResult.CannotVerify;   // no MAC in this file

            // authSafe ContentInfo: SEQUENCE { OID, [0] { OCTET STRING } }
            var ci = kids[1].Children(pfx);
            string ctype = Der.Oid(pfx, ci[0]);
            if (ctype != "1.2.840.113549.1.7.1") return PasswordResult.CannotVerify; // public-key integrity mode
            var explicit0 = ci[1].Children(pfx);
            byte[] authSafe = Der.Octets(pfx, explicit0[0]);

            // MacData: SEQUENCE { DigestInfo SEQUENCE { AlgId SEQUENCE { OID, ... }, OCTET STRING }, salt, iterations }
            var macData = kids[2].Children(pfx);
            var digestInfo = macData[0].Children(pfx);
            string alg = Der.Oid(pfx, digestInfo[0].Children(pfx)[0]);
            byte[] expected = Der.Octets(pfx, digestInfo[1]);
            byte[] salt = Der.Octets(pfx, macData[1]);
            int iterations = macData.Count > 2 ? (int)Der.Integer(pfx, macData[2]) : 1;

            Func<HashAlgorithm> hashFactory;
            Func<byte[], HMAC> hmacFactory;
            int u, v;
            switch (alg)
            {
                case "1.3.14.3.2.26": hashFactory = () => new SHA1Managed(); hmacFactory = k => new HMACSHA1(k); u = 20; v = 64; break;
                case "2.16.840.1.101.3.4.2.1": hashFactory = () => new SHA256Managed(); hmacFactory = k => new HMACSHA256(k); u = 32; v = 64; break;
                case "2.16.840.1.101.3.4.2.2": hashFactory = () => new SHA384Managed(); hmacFactory = k => new HMACSHA384(k); u = 48; v = 128; break;
                case "2.16.840.1.101.3.4.2.3": hashFactory = () => new SHA512Managed(); hmacFactory = k => new HMACSHA512(k); u = 64; v = 128; break;
                default: return PasswordResult.CannotVerify;   // e.g. PBMAC1 - let Windows decide
            }

            foreach (byte[] pw in PasswordForms(password))
            {
                byte[] key = Pkcs12Kdf(hashFactory, u, v, pw, salt, iterations, 3, u);
                byte[] mac;
                using (var h = hmacFactory(key)) mac = h.ComputeHash(authSafe);
                if (Equal(mac, expected)) return PasswordResult.Ok;
            }
            return PasswordResult.Wrong;
        }

        static IEnumerable<byte[]> PasswordForms(string password)
        {
            // BMPString, big-endian, with a two-byte NUL terminator
            byte[] bmp = Encoding.BigEndianUnicode.GetBytes(password);
            byte[] withNul = new byte[bmp.Length + 2];
            Array.Copy(bmp, withNul, bmp.Length);
            yield return withNul;
            if (password.Length == 0) yield return new byte[0];
        }

        static byte[] Pkcs12Kdf(Func<HashAlgorithm> hf, int u, int v, byte[] pw, byte[] salt, int iterations, byte id, int n)
        {
            byte[] D = new byte[v];
            for (int i = 0; i < v; i++) D[i] = id;
            byte[] S = Repeat(salt, salt.Length == 0 ? 0 : v * ((salt.Length + v - 1) / v));
            byte[] P = Repeat(pw, pw.Length == 0 ? 0 : v * ((pw.Length + v - 1) / v));
            byte[] I = new byte[S.Length + P.Length];
            Array.Copy(S, I, S.Length);
            Array.Copy(P, 0, I, S.Length, P.Length);

            byte[] result = new byte[n];
            int c = (n + u - 1) / u;
            using (HashAlgorithm h = hf())
            {
                for (int i = 0; i < c; i++)
                {
                    byte[] buf = new byte[D.Length + I.Length];
                    Array.Copy(D, buf, D.Length);
                    Array.Copy(I, 0, buf, D.Length, I.Length);
                    byte[] A = h.ComputeHash(buf);
                    for (int r = 1; r < iterations; r++) A = h.ComputeHash(A);
                    Array.Copy(A, 0, result, i * u, Math.Min(u, n - i * u));
                    if (i == c - 1) break;
                    byte[] B = Repeat(A, v);
                    for (int j = 0; j < I.Length / v; j++)
                    {
                        int carry = 1;
                        for (int k = v - 1; k >= 0; k--)
                        {
                            int sum = I[j * v + k] + B[k] + carry;
                            I[j * v + k] = (byte)sum;
                            carry = sum >> 8;
                        }
                    }
                }
            }
            return result;
        }

        static byte[] Repeat(byte[] src, int len)
        {
            byte[] r = new byte[len];
            for (int i = 0; i < len; i++) r[i] = src[i % src.Length];
            return r;
        }

        static bool Equal(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int d = 0;
            for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        static bool ContainsOid(byte[] data, string oid)
        {
            byte[] enc = Der.EncodeOid(oid);
            for (int i = 0; i + enc.Length <= data.Length; i++)
            {
                int k = 0;
                while (k < enc.Length && data[i + k] == enc[k]) k++;
                if (k == enc.Length) return true;
            }
            return false;
        }
    }

    /// <summary>Tiny DER/BER reader (definite and indefinite lengths).</summary>
    public sealed class Der
    {
        public int Tag, HeaderStart, ContentStart, ContentLength; // ContentLength = -1 for indefinite
        public int End;
        public bool Constructed { get { return (Tag & 0x20) != 0; } }

        public static Der Parse(byte[] b, int pos)
        {
            var n = new Der { HeaderStart = pos, Tag = b[pos++] };
            if ((n.Tag & 0x1F) == 0x1F) { while ((b[pos++] & 0x80) != 0) { } }
            int len = b[pos++];
            if (len == 0x80) len = -1;
            else if ((len & 0x80) != 0)
            {
                int nb = len & 0x7F;
                len = 0;
                for (int i = 0; i < nb; i++) len = (len << 8) | b[pos++];
            }
            n.ContentStart = pos;
            n.ContentLength = len;
            if (len >= 0) n.End = pos + len;
            else
            {
                int p = pos;
                while (!(b[p] == 0 && b[p + 1] == 0)) p = Parse(b, p).End;
                n.End = p + 2;
                n.ContentLength = p - pos;
            }
            if (n.End > b.Length) throw new InvalidDataException("Truncated DER");
            return n;
        }

        public List<Der> Children(byte[] b)
        {
            var list = new List<Der>();
            int p = ContentStart, stop = ContentStart + ContentLength;
            while (p < stop)
            {
                var c = Parse(b, p);
                list.Add(c);
                p = c.End;
            }
            return list;
        }

        public static byte[] Octets(byte[] b, Der n)
        {
            if (!n.Constructed)
            {
                byte[] r = new byte[n.ContentLength];
                Array.Copy(b, n.ContentStart, r, 0, r.Length);
                return r;
            }
            using (var ms = new MemoryStream())
            {
                foreach (var c in n.Children(b)) { byte[] part = Octets(b, c); ms.Write(part, 0, part.Length); }
                return ms.ToArray();
            }
        }

        public static long Integer(byte[] b, Der n)
        {
            long v = 0;
            for (int i = 0; i < n.ContentLength; i++) v = (v << 8) | b[n.ContentStart + i];
            return v;
        }

        public static string Oid(byte[] b, Der n)
        {
            var sb = new StringBuilder();
            int p = n.ContentStart, end = n.ContentStart + n.ContentLength;
            int first = b[p++];
            sb.Append(first / 40).Append('.').Append(first % 40);
            long val = 0;
            while (p < end)
            {
                val = (val << 7) | (uint)(b[p] & 0x7F);
                if ((b[p] & 0x80) == 0) { sb.Append('.').Append(val); val = 0; }
                p++;
            }
            return sb.ToString();
        }

        public static byte[] EncodeOid(string oid)
        {
            string[] parts = oid.Split('.');
            var body = new List<byte> { (byte)(int.Parse(parts[0]) * 40 + int.Parse(parts[1])) };
            for (int i = 2; i < parts.Length; i++)
            {
                long v = long.Parse(parts[i]);
                var tmp = new Stack<byte>();
                tmp.Push((byte)(v & 0x7F));
                v >>= 7;
                while (v > 0) { tmp.Push((byte)(0x80 | (v & 0x7F))); v >>= 7; }
                body.AddRange(tmp);
            }
            var r = new List<byte> { 0x06, (byte)body.Count };
            r.AddRange(body);
            return r.ToArray();
        }
    }
}
