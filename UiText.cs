using System.Globalization;

public static class UiText
{
    public static bool IsChinese { get { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh"; } }

    public static string T(string chinese, string english)
    {
        return IsChinese ? chinese : english;
    }
}
