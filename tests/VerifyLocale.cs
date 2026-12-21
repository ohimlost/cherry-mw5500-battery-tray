using System;
using System.Globalization;
using System.Threading;
class LocaleTest
{
    [STAThread]
    static int Main(string[] args)
    {
        foreach (string language in new[] {"zh-CN", "zh-TW", "en-US", "fr-FR", "ja-JP"})
        {
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            bool chinese = language.StartsWith("zh-");
            if (UiText.IsChinese != chinese || UiText.T("中文", "English") != (chinese ? "中文" : "English"))
                throw new Exception("Locale selection failed: " + language);
            Console.WriteLine(language + " -> " + (chinese ? "Chinese" : "English"));
        }
        return 0;
    }
}
