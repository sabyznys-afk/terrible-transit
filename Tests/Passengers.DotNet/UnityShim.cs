// Only what the passenger tests take from Unity outside it: a log line and the Assets folder.
namespace UnityEngine
{
    public static class Debug
    {
        public static void Log(object message) => System.Console.WriteLine(message);
    }

    public static class Application
    {
        public static string dataPath => Assets();

        static string Assets([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
            System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here), "..", "..", "Game", "Assets"));
    }
}
