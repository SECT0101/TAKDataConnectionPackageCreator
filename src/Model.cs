using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Serialization;

namespace Tdcpc
{
    public enum AuthMode { ClientCertificate, Enrollment, None }

    public class ServerConfig
    {
        public string Description = "";
        public string Host = "";
        public int Port = 8089;
        public string Protocol = "ssl";
        public AuthMode Auth = AuthMode.ClientCertificate;
        public string CaCertPath = "";
        public string ClientCertPath = "";
        public string Username = "";
        [XmlIgnore] public string CaPassword = "";
        [XmlIgnore] public string ClientPassword = "";
        [XmlIgnore] public string EnrollPassword = "";

        public string ConnectString { get { return Host.Trim() + ":" + Port + ":" + Protocol; } }
        public bool UsesTls { get { return Protocol == "ssl" || Protocol == "quic"; } }

        public ServerConfig Clone() { return (ServerConfig)MemberwiseClone(); }
    }

    public class PrefSetting
    {
        public string Key = "";
        public string Value;            // null = not set (only lock/hide)
        public string JavaClass = "";   // "" = pick from the setting's kind
        public bool Lock;
        public bool Hide;

        public PrefSetting Clone() { return (PrefSetting)MemberwiseClone(); }
    }

    public class BatchRow
    {
        public string CertPath = "";
        public string Callsign = "";
        public string Team = "";
        public string Role = "";
        [XmlIgnore] public string Password = "";
    }

    [XmlRoot("TDCPCProfile")]
    public class PackageConfig
    {
        public string PackageName = "";
        public bool DeleteAfterImport = true;
        public bool ShowConnectionWidget = true;
        public List<ServerConfig> Servers = new List<ServerConfig>();
        public List<string> Files = new List<string>();
        public List<PrefSetting> Settings = new List<PrefSetting>();
        public List<BatchRow> BatchRows = new List<BatchRow>();
        public string BatchOutputFolder = "";

        public PrefSetting GetSetting(string key)
        {
            foreach (var s in Settings) if (s.Key == key) return s;
            return null;
        }

        public void SetValue(string key, string value)
        {
            var s = GetSetting(key);
            if (s == null) { s = new PrefSetting { Key = key }; Settings.Add(s); }
            s.Value = value;
            Prune();
        }

        public void Prune()
        {
            Settings.RemoveAll(x => x.Value == null && !x.Lock && !x.Hide);
        }

        public PackageConfig Clone()
        {
            var c = (PackageConfig)MemberwiseClone();
            c.Servers = Servers.ConvertAll(s => s.Clone());
            c.Files = new List<string>(Files);
            c.Settings = Settings.ConvertAll(s => s.Clone());
            c.BatchRows = new List<BatchRow>(BatchRows);
            return c;
        }

        public static void Save(PackageConfig cfg, string path)
        {
            var ser = new XmlSerializer(typeof(PackageConfig));
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var w = new StreamWriter(path, false, new UTF8Encoding(false)))
                ser.Serialize(w, cfg);
        }

        public static PackageConfig Load(string path)
        {
            var ser = new XmlSerializer(typeof(PackageConfig));
            using (var r = new StreamReader(path))
                return (PackageConfig)ser.Deserialize(r);
        }
    }

    public sealed class BuiltPackage
    {
        public string Manifest = "";
        public string Pref;                 // null when the package has no preferences
        public string PrefEntry;
        public List<KeyValuePair<string, string>> Entries = new List<KeyValuePair<string, string>>(); // zip name -> source path ("" = generated)
    }

    public static class PackageBuilder
    {
        public static readonly string[] Teams = { "White", "Yellow", "Orange", "Magenta", "Red", "Maroon", "Purple", "Dark Blue", "Blue", "Cyan", "Teal", "Green", "Dark Green", "Brown" };
        public static readonly string[] Roles = { "Team Member", "Team Lead", "HQ", "Sniper", "Medic", "Forward Observer", "RTO", "K9" };

        public static string SafeName(string s)
        {
            string r = Regex.Replace(s ?? "", @"[^0-9A-Za-z_\-]+", "_").Trim('_');
            return r.Length == 0 ? "DataPackage" : r;
        }

        // ---------------- validation ----------------

        public static List<string> Validate(PackageConfig cfg)
        {
            var errors = new List<string>();
            if (cfg.Servers.Count == 0 && cfg.Files.Count == 0 && !HasPrefs(cfg))
                errors.Add("The package is empty. Add a server, some files or some settings.");
            int n = 0;
            foreach (var s in cfg.Servers)
            {
                n++;
                string who = "Server " + n + (s.Description.Trim().Length > 0 ? " (" + s.Description.Trim() + ")" : "");
                if (s.Description.Trim().Length == 0) errors.Add(who + ": enter a connection name.");
                string host = s.Host.Trim();
                if (host.Length == 0) errors.Add(who + ": enter the server address.");
                else if (host.Contains(" ") || host.Contains("/") || (host.Contains(":") && !host.StartsWith("[")))
                    errors.Add(who + ": the address should be just a host name or IP (no spaces, slashes or ports).");
                if (s.Port < 1 || s.Port > 65535) errors.Add(who + ": the port must be 1 to 65535.");
                if (s.UsesTls)
                {
                    if (s.CaCertPath.Trim().Length == 0) errors.Add(who + ": choose the CA (trust store) certificate.");
                    else if (!File.Exists(s.CaCertPath)) errors.Add(who + ": the CA certificate file was not found: " + s.CaCertPath);
                    if (s.Auth == AuthMode.ClientCertificate)
                    {
                        if (s.ClientCertPath.Trim().Length == 0) errors.Add(who + ": choose the client certificate (or switch to enrollment).");
                        else if (!File.Exists(s.ClientCertPath)) errors.Add(who + ": the client certificate file was not found: " + s.ClientCertPath);
                    }
                }
            }
            foreach (var f in cfg.Files)
                if (!File.Exists(f)) errors.Add("File not found: " + f);
            return errors;
        }

        static bool HasPrefs(PackageConfig cfg)
        {
            foreach (var s in cfg.Settings) if (s.Value != null || s.Lock || s.Hide) return true;
            return false;
        }

        // ---------------- building ----------------

        public static BuiltPackage Plan(PackageConfig cfg)
        {
            var bp = new BuiltPackage();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var certEntry = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string name = cfg.PackageName.Trim().Length > 0 ? cfg.PackageName.Trim()
                        : (cfg.Servers.Count > 0 ? cfg.Servers[0].Description.Trim() : "Data Package");

            Func<string, string, string> uniq = (folder, file) =>
            {
                string baseName = Path.GetFileNameWithoutExtension(file), ext = Path.GetExtension(file);
                string candidate = folder + file;
                for (int i = 2; used.Contains(candidate); i++) candidate = folder + baseName + "_" + i + ext;
                used.Add(candidate);
                return candidate;
            };
            Func<string, string> certFor = path =>
            {
                string full = Path.GetFullPath(path);
                string e;
                if (!certEntry.TryGetValue(full, out e))
                {
                    e = uniq("certs/", Path.GetFileName(full));
                    certEntry[full] = e;
                    bp.Entries.Add(new KeyValuePair<string, string>(e, full));
                }
                return "cert/" + e.Substring("certs/".Length);
            };

            bool needPref = cfg.Servers.Count > 0 || HasPrefs(cfg);
            if (needPref) bp.PrefEntry = uniq("certs/", SafeName(name) + ".pref");

            // preferences
            if (needPref)
            {
                var sb = new StringBuilder();
                sb.Append("<?xml version='1.0' encoding='UTF-8' standalone='yes'?>\n<preferences>\n");
                if (cfg.Servers.Count > 0)
                {
                    sb.Append("  <preference version=\"1\" name=\"cot_streams\">\n");
                    Entry(sb, "count", "Integer", cfg.Servers.Count.ToString());
                    for (int i = 0; i < cfg.Servers.Count; i++)
                    {
                        var s = cfg.Servers[i];
                        Entry(sb, "description" + i, "String", s.Description.Trim());
                        Entry(sb, "enabled" + i, "Boolean", "true");
                        Entry(sb, "connectString" + i, "String", s.ConnectString);
                        if (s.UsesTls)
                        {
                            Entry(sb, "caLocation" + i, "String", certFor(s.CaCertPath));
                            Entry(sb, "caPassword" + i, "String", s.CaPassword ?? "");
                            if (s.Auth == AuthMode.ClientCertificate)
                            {
                                Entry(sb, "certificateLocation" + i, "String", certFor(s.ClientCertPath));
                                Entry(sb, "clientPassword" + i, "String", s.ClientPassword ?? "");
                            }
                            else if (s.Auth == AuthMode.Enrollment)
                            {
                                Entry(sb, "enrollForCertificateWithTrust" + i, "Boolean", "true");
                                Entry(sb, "useAuth" + i, "Boolean", "true");
                                Entry(sb, "cacheCreds" + i, "String", "Cache credentials");
                                if ((s.Username ?? "").Trim().Length > 0) Entry(sb, "username" + i, "String", s.Username.Trim());
                                if ((s.EnrollPassword ?? "").Length > 0) Entry(sb, "password" + i, "String", s.EnrollPassword);
                            }
                        }
                    }
                    sb.Append("  </preference>\n");
                }

                sb.Append("  <preference version=\"1\" name=\"com.atakmap.app_preferences\">\n");
                if (cfg.Servers.Count > 0)
                {
                    Entry(sb, "displayServerConnectionWidget", "Boolean", cfg.ShowConnectionWidget ? "true" : "false");
                    // app-wide defaults from the first TLS server, as TAK Server's own packages do
                    var first = cfg.Servers.Find(x => x.UsesTls);
                    if (first != null)
                    {
                        Entry(sb, "caLocation", "String", certFor(first.CaCertPath));
                        Entry(sb, "caPassword", "String", first.CaPassword ?? "");
                        if (first.Auth == AuthMode.ClientCertificate)
                        {
                            Entry(sb, "certificateLocation", "String", certFor(first.ClientCertPath));
                            Entry(sb, "clientPassword", "String", first.ClientPassword ?? "");
                        }
                    }
                }
                foreach (var st in cfg.Settings)
                {
                    if (st.Value != null && !AtakPrefs.ManagedKeys.Contains(st.Key))
                        Entry(sb, st.Key, ClassFor(st), st.Value);
                }
                foreach (var st in cfg.Settings)
                {
                    if (st.Hide) Entry(sb, "hidePreferenceItem_" + st.Key, "Boolean", "true");
                    if (st.Lock) Entry(sb, "disablePreferenceItem_" + st.Key, "Boolean", "true");
                }
                sb.Append("  </preference>\n</preferences>\n");
                bp.Pref = sb.ToString();
            }

            // other files
            foreach (var f in cfg.Files)
                bp.Entries.Add(new KeyValuePair<string, string>(uniq("", Path.GetFileName(f)), Path.GetFullPath(f)));

            // manifest
            var m = new StringBuilder();
            m.Append("<MissionPackageManifest version=\"2\">\n  <Configuration>\n");
            m.Append("    <Parameter name=\"uid\" value=\"").Append(Guid.NewGuid().ToString()).Append("\"/>\n");
            m.Append("    <Parameter name=\"name\" value=\"").Append(Esc(name)).Append("\"/>\n");
            m.Append("    <Parameter name=\"onReceiveDelete\" value=\"").Append(cfg.DeleteAfterImport ? "true" : "false").Append("\"/>\n");
            m.Append("  </Configuration>\n  <Contents>\n");
            if (bp.PrefEntry != null)
                m.Append("    <Content ignore=\"false\" zipEntry=\"").Append(Esc(bp.PrefEntry)).Append("\"/>\n");
            foreach (var e in bp.Entries)
                m.Append("    <Content ignore=\"false\" zipEntry=\"").Append(Esc(e.Key)).Append("\"/>\n");
            m.Append("  </Contents>\n</MissionPackageManifest>\n");
            bp.Manifest = m.ToString();
            return bp;
        }

        static string ClassFor(PrefSetting st)
        {
            if (!string.IsNullOrEmpty(st.JavaClass)) return st.JavaClass;
            var p = AtakPrefs.Find(st.Key);
            if (p != null && p.Kind == PrefKind.Bool) return "Boolean";
            if (st.Value == "true" || st.Value == "false") return p == null ? "Boolean" : "String";
            return "String";
        }

        static void Entry(StringBuilder sb, string key, string cls, string value)
        {
            sb.Append("    <entry key=\"").Append(Esc(key)).Append("\" class=\"class java.lang.")
              .Append(cls).Append("\">").Append(Esc(value)).Append("</entry>\n");
        }

        static string Esc(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&apos;"); break;
                    default:
                        if (c < 0x20 && c != '\t' && c != '\n' && c != '\r') continue; // not allowed in XML
                        sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>Builds the zip. Writes to a temp file first so a failure never leaves a broken package.</summary>
        public static void Build(PackageConfig cfg, string zipPath)
        {
            var plan = Plan(cfg);
            string full = Path.GetFullPath(zipPath);
            foreach (var e in plan.Entries)
                if (string.Equals(e.Value, full, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The output file is also one of the files to include. Save the package somewhere else or under another name.");

            string tmp = zipPath + ".tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite))
                using (var zw = new ZipWriter(fs))
                {
                    var utf8 = new UTF8Encoding(false);
                    zw.Add("MANIFEST/manifest.xml", utf8.GetBytes(plan.Manifest));
                    if (plan.Pref != null) zw.Add(plan.PrefEntry, utf8.GetBytes(plan.Pref));
                    foreach (var e in plan.Entries) zw.AddFile(e.Key, e.Value);
                    zw.Finish();
                }
                if (File.Exists(zipPath)) File.Delete(zipPath);
                File.Move(tmp, zipPath);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        // ---------------- batch ----------------

        public static PackageConfig ForBatchRow(PackageConfig cfg, BatchRow row)
        {
            var c = cfg.Clone();
            foreach (var s in c.Servers)
                if (s.UsesTls && s.Auth == AuthMode.ClientCertificate && row.CertPath.Trim().Length > 0)
                {
                    s.ClientCertPath = row.CertPath.Trim();
                    if (!string.IsNullOrEmpty(row.Password)) s.ClientPassword = row.Password;
                }
            if (row.Callsign.Trim().Length > 0) c.SetValue("locationCallsign", row.Callsign.Trim());
            if (row.Team.Trim().Length > 0) c.SetValue("locationTeam", row.Team.Trim());
            if (row.Role.Trim().Length > 0) c.SetValue("atakRoleType", row.Role.Trim());
            string who = BatchName(row);
            c.PackageName = (cfg.PackageName.Trim().Length > 0 ? cfg.PackageName.Trim() : (cfg.Servers.Count > 0 ? cfg.Servers[0].Description.Trim() : "Package")) + " - " + who;
            c.BatchRows = new List<BatchRow>();
            return c;
        }

        public static string BatchName(BatchRow row)
        {
            if (row.Callsign.Trim().Length > 0) return row.Callsign.Trim();
            if (row.CertPath.Trim().Length > 0) return Path.GetFileNameWithoutExtension(row.CertPath.Trim());
            return "user";
        }

        public static List<BatchRow> ReadCsv(string path)
        {
            var rows = new List<BatchRow>();
            string baseDir = Path.GetDirectoryName(Path.GetFullPath(path));
            bool first = true;
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.Trim().Length == 0) continue;
                var f = SplitCsv(line);
                if (first)
                {
                    first = false;
                    string h = string.Join(",", f.ToArray()).ToLowerInvariant();
                    if (h.Contains("callsign") || h.Contains("cert")) continue;  // header row
                }
                string cert = f.Count > 0 ? f[0].Trim() : "";
                if (cert.Length > 0 && !Path.IsPathRooted(cert)) cert = Path.Combine(baseDir, cert);
                rows.Add(new BatchRow
                {
                    CertPath = cert,
                    Callsign = f.Count > 1 ? f[1].Trim() : "",
                    Team = f.Count > 2 ? f[2].Trim() : "",
                    Role = f.Count > 3 ? f[3].Trim() : "",
                    Password = f.Count > 4 ? f[4] : "",
                });
            }
            return rows;
        }

        public static void WriteCsvTemplate(string path)
        {
            File.WriteAllText(path,
                "cert_file,callsign,team,role,cert_password\r\n" +
                "user1.p12,ALPHA-1,Cyan,Team Lead,\r\n" +
                "user2.p12,ALPHA-2,Cyan,Team Member,\r\n" +
                ",BRAVO-1,Green,RTO,\r\n" +
                "# cert_file may be left blank for enrollment packages. cert_password blank = use the one on the Servers tab.\r\n" +
                "# Teams: " + string.Join(" / ", Teams) + "\r\n" +
                "# Roles: " + string.Join(" / ", Roles) + "\r\n", Encoding.UTF8);
        }

        static List<string> SplitCsv(string line)
        {
            var r = new List<string>();
            if (line.TrimStart().StartsWith("#")) return r;
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { r.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(c);
            }
            r.Add(sb.ToString());
            return r;
        }

        // ---------------- opening an existing package ----------------

        public static PackageConfig Open(string zipPath, string extractDir, List<string> notes)
        {
            var entries = ZipReader.ReadAll(zipPath);
            var cfg = new PackageConfig { DeleteAfterImport = false };
            Directory.CreateDirectory(extractDir);
            var extracted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Func<string, string> extract = entryName =>
            {
                string p;
                if (extracted.TryGetValue(entryName, out p)) return p;
                byte[] data = null;
                foreach (var e in entries) if (e.Key == entryName) { data = e.Value; break; }
                if (data == null) return null;
                string sub = Path.Combine(extractDir, extracted.Count.ToString());
                Directory.CreateDirectory(sub);
                p = Path.Combine(sub, Path.GetFileName(entryName));
                File.WriteAllBytes(p, data);
                extracted[entryName] = p;
                return p;
            };
            Func<string, string> findByFile = loc =>
            {
                if (string.IsNullOrEmpty(loc)) return null;
                string fn = Path.GetFileName(loc.Replace('\\', '/'));
                foreach (var e in entries)
                    if (string.Equals(Path.GetFileName(e.Key), fn, StringComparison.OrdinalIgnoreCase)) return e.Key;
                return null;
            };

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
            {
                if (e.Key.Equals("MANIFEST/manifest.xml", StringComparison.OrdinalIgnoreCase))
                {
                    used.Add(e.Key);
                    try
                    {
                        var doc = new XmlDocument();
                        doc.LoadXml(Encoding.UTF8.GetString(e.Value));
                        foreach (XmlElement p in doc.GetElementsByTagName("Parameter"))
                        {
                            if (p.GetAttribute("name") == "name") cfg.PackageName = p.GetAttribute("value");
                            if (p.GetAttribute("name") == "onReceiveDelete") cfg.DeleteAfterImport = p.GetAttribute("value") == "true";
                        }
                    }
                    catch (Exception ex) { notes.Add("Could not read the manifest: " + ex.Message); }
                }
            }

            foreach (var e in entries)
            {
                if (!e.Key.EndsWith(".pref", StringComparison.OrdinalIgnoreCase)) continue;
                used.Add(e.Key);
                XmlDocument doc;
                try { doc = new XmlDocument(); doc.LoadXml(Encoding.UTF8.GetString(e.Value).TrimStart('﻿')); }
                catch (Exception ex) { notes.Add("Could not read " + e.Key + ": " + ex.Message); continue; }

                var streams = new Dictionary<string, string>();
                var app = new List<KeyValuePair<string, KeyValuePair<string, string>>>();
                foreach (XmlElement pref in doc.GetElementsByTagName("preference"))
                {
                    string pname = pref.GetAttribute("name");
                    foreach (XmlElement en in pref.GetElementsByTagName("entry"))
                    {
                        string k = en.GetAttribute("key"), v = en.InnerText;
                        string cls = en.GetAttribute("class").Replace("class java.lang.", "");
                        if (pname == "cot_streams") streams[k] = v;
                        else app.Add(new KeyValuePair<string, KeyValuePair<string, string>>(k, new KeyValuePair<string, string>(cls, v)));
                    }
                }
                var appMap = new Dictionary<string, string>();
                foreach (var a in app) appMap[a.Key] = a.Value.Value;

                int count = 0;
                string cs;
                if (streams.TryGetValue("count", out cs)) int.TryParse(cs, out count);
                for (int i = 0; i < count; i++)
                {
                    string g;
                    var s = new ServerConfig();
                    s.Description = streams.TryGetValue("description" + i, out g) ? g : "Server " + (i + 1);
                    string conn = streams.TryGetValue("connectString" + i, out g) ? g : "";
                    string[] parts = conn.Split(':');
                    if (parts.Length >= 3)
                    {
                        s.Protocol = parts[parts.Length - 1].ToLowerInvariant();
                        int port; int.TryParse(parts[parts.Length - 2], out port); s.Port = port;
                        s.Host = string.Join(":", parts, 0, parts.Length - 2);
                    }
                    else s.Host = conn;
                    bool tls = s.UsesTls;
                    // Packages made by TAK Server keep the certs only in the app-wide defaults;
                    // use those only when this connection has no certificate keys of its own.
                    bool ownCerts = streams.ContainsKey("caLocation" + i) || streams.ContainsKey("certificateLocation" + i);
                    bool useDefaults = tls && !ownCerts;
                    bool enroll = Get(streams, "enrollForCertificateWithTrust" + i) == "true";
                    string ca = tls ? (Get(streams, "caLocation" + i) ?? (useDefaults ? Get(appMap, "caLocation") : null)) : null;
                    s.CaPassword = tls ? (Get(streams, "caPassword" + i) ?? (useDefaults ? Get(appMap, "caPassword") : null) ?? "") : "";
                    string client = tls && !enroll ? (Get(streams, "certificateLocation" + i) ?? (useDefaults ? Get(appMap, "certificateLocation") : null)) : null;
                    s.ClientPassword = client != null ? (Get(streams, "clientPassword" + i) ?? (useDefaults ? Get(appMap, "clientPassword") : null) ?? "") : "";
                    s.Username = Get(streams, "username" + i) ?? "";
                    s.EnrollPassword = Get(streams, "password" + i) ?? "";
                    string caEntry = findByFile(ca), clEntry = findByFile(client);
                    if (caEntry != null) { s.CaCertPath = extract(caEntry); used.Add(caEntry); }
                    else if (!string.IsNullOrEmpty(ca)) notes.Add(s.Description + ": the CA certificate " + ca + " is not in the package.");
                    if (clEntry != null) { s.ClientCertPath = extract(clEntry); used.Add(clEntry); }
                    else if (!string.IsNullOrEmpty(client)) notes.Add(s.Description + ": the client certificate " + client + " is not in the package.");
                    s.Auth = !s.UsesTls ? AuthMode.None : (enroll || clEntry == null ? AuthMode.Enrollment : AuthMode.ClientCertificate);
                    cfg.Servers.Add(s);
                }

                foreach (var a in app)
                {
                    string k = a.Key, cls = a.Value.Key, v = a.Value.Value;
                    if (k == "displayServerConnectionWidget") { cfg.ShowConnectionWidget = v == "true"; continue; }
                    if (AtakPrefs.ManagedKeys.Contains(k)) continue;
                    if (k.StartsWith("hidePreferenceItem_") && v == "true") { Ensure(cfg, k.Substring(19)).Hide = true; continue; }
                    if (k.StartsWith("disablePreferenceItem_") && v == "true") { Ensure(cfg, k.Substring(22)).Lock = true; continue; }
                    var st = Ensure(cfg, k);
                    st.Value = v;
                    var known = AtakPrefs.Find(k);
                    if (known == null || (cls != "String" && cls != "Boolean")) st.JavaClass = cls;
                }
            }

            foreach (var e in entries)
            {
                if (used.Contains(e.Key)) continue;
                string p = extract(e.Key);
                if (p != null) cfg.Files.Add(p);
            }
            if (cfg.PackageName.Length == 0) cfg.PackageName = Path.GetFileNameWithoutExtension(zipPath);
            return cfg;
        }

        static string Get(Dictionary<string, string> d, string k)
        {
            string v;
            return d.TryGetValue(k, out v) ? v : null;
        }

        static PrefSetting Ensure(PackageConfig cfg, string key)
        {
            var s = cfg.GetSetting(key);
            if (s == null) { s = new PrefSetting { Key = key }; cfg.Settings.Add(s); }
            return s;
        }
    }
}
