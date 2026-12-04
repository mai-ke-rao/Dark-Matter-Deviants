using System;
using System.IO;
using DMD.Core;

namespace DMD
{
    public static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--sim") return Tools.BalanceRunner.Run(args);
            try
            {
                using var game = new GameRoot();
                game.Run();
                return 0;
            }
            catch (Exception ex)
            {
                // Leave a crash log next to the settings so players can report it.
                try
                {
                    Directory.CreateDirectory(Storage.Dir);
                    File.WriteAllText(Path.Combine(Storage.Dir, "crash.log"), DateTime.Now + Environment.NewLine + ex);
                }
                catch { }
                throw;
            }
        }
    }
}
