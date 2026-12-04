using System;
using System.Globalization;
using System.Resources;
using System.Threading;

[assembly: NeutralResourcesLanguage("en", UltimateResourceFallbackLocation.MainAssembly)]

namespace ZedSnap
{
    internal static class Strings
    {
        internal const string ResourceName = "ZedSnap.Resources.Strings";
        private static readonly ResourceManager resources = new ResourceManager(ResourceName, typeof(Strings).Assembly);

        internal static void SetLocale(string locale)
        {
            // ZedSnap supplies --locale; direct launches use the Windows UI culture.
            // ResourceManager handles region -> language -> English fallback.
            CultureInfo culture = Thread.CurrentThread.CurrentUICulture;
            if (!String.IsNullOrWhiteSpace(locale))
            {
                try { culture = CultureInfo.GetCultureInfo(locale.Trim().Replace('_', '-')); }
                catch (CultureNotFoundException) { culture = CultureInfo.GetCultureInfo("en"); }
            }
            Thread.CurrentThread.CurrentUICulture = culture;
        }

        internal static string Get(string key)
        {
            return resources.GetString(key, Thread.CurrentThread.CurrentUICulture) ?? key;
        }

        internal static string ScrollHint(string key)
        {
            return resources.GetString(key + "Hint", Thread.CurrentThread.CurrentUICulture) ?? Get(key);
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
