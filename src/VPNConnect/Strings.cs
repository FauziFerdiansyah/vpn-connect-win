namespace VPNConnect
{
    /// <summary>
    /// Every user-facing string goes through L("indonesia", "english"). The choice is "en" (default), "id", or
    /// "system", which follows the Windows display language, same as the Android app.
    /// </summary>
    static class S
    {
        public static bool English = true;

        public static void Apply(string choice) =>
            English = choice == "system" ? System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "id" : choice != "id";

        public static string L(string id, string en) => English ? en : id;
    }
}
