using System;
using System.Collections.Generic;

namespace Tdcpc
{
    public enum PrefKind { Bool, List, Text, Menu }

    public sealed class AtakPref
    {
        public readonly string Category, Title, Key, Default;
        public readonly PrefKind Kind;
        public readonly string[] Entries, Values;
        public readonly bool CanLock;   // listed in ATAK's SupportedPreferenceDisable.txt

        public AtakPref(string category, string title, string key, PrefKind kind, string def,
                        string[] entries, string[] values, bool canLock)
        {
            Category = category; Title = title; Key = key; Kind = kind; Default = def;
            Entries = entries; Values = values; CanLock = canLock;
        }

        /// <summary>Display text for a stored value (list values show their label).</summary>
        public string Display(string value)
        {
            if (value == null) return "";
            if (Kind == PrefKind.List && Values != null)
                for (int i = 0; i < Values.Length; i++)
                    if (Values[i] == value) return Entries[i];
            if (Kind == PrefKind.Bool) return value == "true" ? "On" : "Off";
            return value;
        }
    }

    public static partial class AtakPrefs
    {
        static AtakPref[] all;
        static Dictionary<string, AtakPref> byKey;

        public static AtakPref[] All
        {
            get { if (all == null) Init(); return all; }
        }

        public static AtakPref Find(string key)
        {
            if (all == null) Init();
            AtakPref p;
            return byKey.TryGetValue(key, out p) ? p : null;
        }

        static void Init()
        {
            all = Build();
            byKey = new Dictionary<string, AtakPref>(StringComparer.Ordinal);
            foreach (var p in all) if (!byKey.ContainsKey(p.Key)) byKey.Add(p.Key, p);
        }

        // Keys the Servers tab writes itself; not offered as free settings.
        public static readonly HashSet<string> ManagedKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "caLocation", "caPassword", "certificateLocation", "clientPassword", "displayServerConnectionWidget",
        };
    }
}
