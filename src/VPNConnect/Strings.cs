namespace VPNConnect
{
    /// <summary>Every user-facing string goes through L("indonesia", "english"). Indonesian is the default.</summary>
    static class S
    {
        public static bool English;

        public static string L(string id, string en) => English ? en : id;
    }
}
