using System;
using System.Collections;
using System.Globalization;
using System.Resources;
using System.Threading;
using ZedSnap;

internal static class ScreenshotLocalizationTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && args[0] == "--standalone")
            {
                Strings.SetLocale("zh-CN");
                Check(Strings.Get("Save") == "保存", "standalone exe embeds Simplified Chinese");
                Strings.SetLocale("zh-TW");
                Check(Strings.Get("Save") == "儲存", "standalone exe embeds Traditional Chinese");
                Strings.SetLocale("ja-JP");
                Check(Strings.Get("TrayLanguage") == "言語", "standalone exe embeds Japanese");
                Strings.SetLocale("fr-FR");
                Check(Strings.Get("Save") == "Save", "unsupported locale falls back to embedded English");
                Console.WriteLine("PASS: standalone single-exe embedded localization and English fallback");
                return 0;
            }
            foreach (string locale in new[] { "zh", "zh-CN", "zh_CN", "ZH-cn", "zh-Hans", "zh-SG" })
            {
                Strings.SetLocale(locale);
                Check(Strings.Get("Save") == "保存", "Chinese parent resource: " + locale);
                Check(Strings.Get("AppTitle") == "ZedSnap 截图工具", "Chinese title: " + locale);
                Check(Strings.Get("NoCapturedFrames") == "尚未捕获任何图像。", "translated app errors: " + locale);
            }
            foreach (string locale in new[] { "zh-Hant", "zh-HK", "zh-MO", "zh_TW", "zh-TW" })
            {
                Strings.SetLocale(locale);
                Check(Strings.Get("Save") == "儲存", "Traditional Chinese save: " + locale);
                Check(Strings.Get("TrayKeys") == "快速鍵設定…", "Traditional Chinese shortcuts: " + locale);
            }
            Check(Thread.CurrentThread.CurrentUICulture.Name == "zh-TW", "preserve requested UI culture, not a custom language switch");
            foreach (string locale in new[] { "ja", "ja-JP", "ja_JP" })
            {
                Strings.SetLocale(locale);
                Check(Strings.Get("TrayLanguage") == "言語", "Japanese tray language: " + locale);
                Check(Strings.Get("Ocr") == "文字を抽出 (OCR)", "Japanese capture toolbar: " + locale);
            }
            foreach (string locale in new[] { "en", "en-US", "en_GB", "fr-FR", "invalid locale!" })
            {
                Strings.SetLocale(locale);
                Check(Strings.Get("Save") == "Save", "English/unsupported/invalid locale fallback: " + locale);
            }
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            Strings.SetLocale(null);
            Check(Strings.Get("Save") == "保存", "standalone launch uses current Windows UI culture");
            Strings.SetLocale(" ");
            Check(Strings.Get("Save") == "保存", "empty locale keeps current UI culture");
            Check(Strings.Get("UnknownResourceKey") == "UnknownResourceKey", "missing key does not crash UI");
            Check(Strings.Format("ShapeTooltip", "形状", "圆形") == "形状：圆形", "translated punctuation and formatting");
            Check(Strings.Format("ScrollPreviewTitle", 626, 3540) == "滚动截图预览 — 626 × 3540", "preview formatting");
            Check(Strings.Error("SaveFailed", new Exception("details")).StartsWith("无法保存图片。"), "translated error context");

            var english = Strings.GetResourceSet(CultureInfo.InvariantCulture);
            Check(english != null, "embedded English resource set loads");
            var chinese = Strings.GetResourceSet(CultureInfo.GetCultureInfo("zh"));
            Check(chinese != null, "embedded Simplified Chinese resource set loads directly");
            var japanese = Strings.GetResourceSet(CultureInfo.GetCultureInfo("ja"));
            Check(japanese != null, "embedded Japanese resource set loads directly");
            var traditional = Strings.GetResourceSet(CultureInfo.GetCultureInfo("zh-Hant"));
            Check(traditional != null, "embedded Traditional Chinese resource set loads directly");
            int count = 0;
            foreach (DictionaryEntry entry in english)
            {
                string key = (string)entry.Key;
                Check(!String.IsNullOrWhiteSpace(chinese.GetString(key)), "missing Chinese resource: " + key);
                String.Format(CultureInfo.InvariantCulture, (string)entry.Value, "a", "b", "c");
                String.Format(CultureInfo.InvariantCulture, chinese.GetString(key), "a", "b", "c");
                Check(!String.IsNullOrWhiteSpace(japanese.GetString(key)), "missing Japanese resource: " + key);
                Check(!String.IsNullOrWhiteSpace(traditional.GetString(key)), "missing Traditional Chinese resource: " + key);
                count++;
            }
            foreach (DictionaryEntry entry in chinese)
                Check(english.GetString((string)entry.Key) != null, "orphan Chinese key: " + entry.Key);
            Console.WriteLine("PASS: " + count + " keys in English, Simplified Chinese, Traditional Chinese and Japanese, culture/parent/invalid fallback, titles, messages, formatting and errors");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
