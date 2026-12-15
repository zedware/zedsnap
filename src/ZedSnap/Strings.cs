using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Resources;
using System.Threading;

[assembly: NeutralResourcesLanguage("en", UltimateResourceFallbackLocation.MainAssembly)]

namespace ZedSnap
{
    internal static class Strings
    {
        internal const string ResourceName = "ZedSnap.Resources.Strings";
        private static readonly object cacheLock = new object();
        private static readonly Dictionary<string, ResourceSet> resourceSets =
            new Dictionary<string, ResourceSet>(StringComparer.OrdinalIgnoreCase);

        internal static void SetLocale(string locale)
        {
            // ZedSnap supplies --locale; direct launches use the Windows UI culture.
            // Lookup walks region -> parent language -> embedded English fallback.
            CultureInfo culture = Thread.CurrentThread.CurrentUICulture;
            if (!String.IsNullOrWhiteSpace(locale))
            {
                try { culture = CultureInfo.GetCultureInfo(locale.Trim().Replace('_', '-')); }
                catch (CultureNotFoundException) { culture = CultureInfo.GetCultureInfo("en"); }
            }
            Thread.CurrentThread.CurrentUICulture = culture;
        }

        internal static ResourceSet GetResourceSet(CultureInfo culture)
        {
            string cultureName = culture == null ? "" : culture.Name;
            lock (cacheLock)
            {
                ResourceSet set;
                if (resourceSets.TryGetValue(cultureName, out set)) return set;

                string manifestName = String.IsNullOrEmpty(cultureName)
                    ? ResourceName + ".resources"
                    : ResourceName + "." + cultureName + ".resources";
                Stream stream = typeof(Strings).Assembly.GetManifestResourceStream(manifestName);
                if (stream != null)
                {
                    set = new ResourceSet(stream);
                }
                resourceSets[cultureName] = set;
                return set;
            }
        }

        private static string Lookup(string key, CultureInfo culture)
        {
            for (CultureInfo current = culture; current != null && !String.IsNullOrEmpty(current.Name); current = current.Parent)
            {
                ResourceSet set = GetResourceSet(current);
                if (set != null)
                {
                    string value = set.GetString(key);
                    if (value != null) return value;
                }
            }
            ResourceSet neutral = GetResourceSet(CultureInfo.InvariantCulture);
            return neutral == null ? null : neutral.GetString(key);
        }

        internal static string Get(string key)
        {
            return Lookup(key, Thread.CurrentThread.CurrentUICulture) ?? key;
        }

        internal static string ScrollHint(string key)
        {
            return Lookup(key + "Hint", Thread.CurrentThread.CurrentUICulture) ?? Get(key);
        }

        internal static string Format(string key, params object[] arguments)
        {
            return String.Format(Thread.CurrentThread.CurrentCulture, Get(key), arguments);
        }

        internal static string Error(string key, Exception error)
        {
            // App-owned context is translated; OS/.NET diagnostic details keep
            // the language supplied by the installed Windows/framework runtime.
            return Get(key) + (error == null ? "" : Environment.NewLine + error.Message);
        }
    }
}
