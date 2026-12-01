using System;
using System.Configuration;
using System.Linq;
using System.IO;

namespace RegressionTestTool
{
    internal sealed class ToolConfig
    {
        public string Area { get; set; }
        public string AreaRootPath { get; set; }
        public string ResultCsvPath { get; set; }

        public string OracleProviderName { get; set; }
        public string OracleConnectionString { get; set; }
        public string OracleDllPath { get; set; }

        public string RvDllPath { get; set; }
        public string RvService { get; set; }
        public string RvNetwork { get; set; }
        public string RvDaemon { get; set; }
        public string Mes2R2RTargetSubject { get; set; }
        public string Mes2R2RListenSubject { get; set; }
        public int RvReplyTimeoutSeconds { get; set; }

        public static ToolConfig LoadFromAppConfig()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string area = ReadRequired("Area", fallbackKey: "Machines");
            string areaRoot = ReadOptional("AreaRootPath");

            if (string.IsNullOrWhiteSpace(areaRoot))
            {
                areaRoot = ReadRequired(area, fallbackKey: null);
            }

            areaRoot = NormalizePath(areaRoot, exeDir);

            string csvPath = ReadOptional("ResultCsvPath");
            if (string.IsNullOrWhiteSpace(csvPath))
            {
                csvPath = Path.Combine(exeDir, "Result", string.Format("{0}_{1:yyyyMMdd_HHmmss}.csv", area, DateTime.Now));
            }
            csvPath = NormalizePath(csvPath, exeDir);

            int timeoutSeconds = 30;
            string timeoutText = ReadOptional("RvReplyTimeoutSeconds");
            if (!string.IsNullOrWhiteSpace(timeoutText))
            {
                int parsed;
                if (!int.TryParse(timeoutText, out parsed) || parsed <= 0)
                {
                    throw new ConfigurationErrorsException("RvReplyTimeoutSeconds 必须是正整数。");
                }

                timeoutSeconds = parsed;
            }

            return new ToolConfig
            {
                Area = area,
                AreaRootPath = areaRoot,
                ResultCsvPath = csvPath,
                OracleProviderName = ReadOptional("OracleProviderName") ?? "Oracle.ManagedDataAccess.Client",
                OracleConnectionString = ReadOptional("OracleConnectionString"),
                OracleDllPath = NormalizePath(ReadOptional("OracleDllPath") ?? @".\Oracle.ManagedDataAccess.dll", exeDir),
                RvDllPath = NormalizePath(ReadOptional("RvDllPath") ?? @".\TIBCO.Rendezvous.dll", exeDir),
                RvService = ReadOptional("RvService"),
                RvNetwork = ReadOptional("RvNetwork"),
                RvDaemon = ReadOptional("RvDaemon"),
                Mes2R2RTargetSubject = ReadOptional("Mes2R2RTargetSubject"),
                Mes2R2RListenSubject = ReadOptional("Mes2R2RListenSubject"),
                RvReplyTimeoutSeconds = timeoutSeconds
            };
        }

        private static string ReadRequired(string key, string fallbackKey)
        {
            string value = ReadOptional(key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            if (!string.IsNullOrWhiteSpace(fallbackKey))
            {
                value = ReadOptional(fallbackKey);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            throw new ConfigurationErrorsException(string.Format("缺少配置键: {0}", key));
        }

        private static string ReadOptional(string key)
        {
            var appSettings = ConfigurationManager.AppSettings;
            string value = appSettings[key];
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            var matchedKey = appSettings.AllKeys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(matchedKey))
            {
                return null;
            }

            return appSettings[matchedKey];
        }

        private static string NormalizePath(string path, string baseDir)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return path;
            }

            return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(baseDir, path));
        }
    }
}
