using System;

namespace RegressionTestTool
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                var config = ToolConfig.LoadFromAppConfig();
                var runner = new RegressionRunner(config);
                runner.Run();
                return 0;
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[Fatal] " + ex.Message);
                Console.ResetColor();
                Console.Read();
                return 1;
            }
        }
    }
}
