using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace RegressionTestTool
{
    internal sealed class OracleSqlExecutor
    {
        private readonly ToolConfig _config;

        public OracleSqlExecutor(ToolConfig config)
        {
            _config = config;
        }

        public string Execute(string sqlText)
        {
            if (string.IsNullOrWhiteSpace(_config.OracleConnectionString))
            {
                throw new InvalidOperationException("缺少 OracleConnectionString 配置，无法执行 SQL。");
            }

            string finalSql = BuildExecutableSql(sqlText ?? string.Empty);
            Assembly oracleAssembly = LoadOracleAssembly();
            Type connectionType = oracleAssembly.GetType("Oracle.ManagedDataAccess.Client.OracleConnection", true);
            Type commandType = oracleAssembly.GetType("Oracle.ManagedDataAccess.Client.OracleCommand", true);

            object conn = null;
            object cmd = null;
            try
            {
                conn = Activator.CreateInstance(connectionType, _config.OracleConnectionString);
                connectionType.GetMethod("Open").Invoke(conn, null);
                cmd = Activator.CreateInstance(commandType, finalSql, conn);
                commandType.GetProperty("CommandTimeout").SetValue(cmd, 600, null);
                int rows = (int)commandType.GetMethod("ExecuteNonQuery").Invoke(cmd, null);
                return "RowsAffected=" + rows;
            }
            finally
            {
                DisposeIfNeeded(cmd);
                DisposeIfNeeded(conn);
            }
        }

        private Assembly LoadOracleAssembly()
        {
            string dllPath = _config.OracleDllPath;
            if (!string.IsNullOrWhiteSpace(dllPath) && File.Exists(dllPath))
            {
                return Assembly.LoadFrom(dllPath);
            }

            try
            {
                return Assembly.Load("Oracle.ManagedDataAccess");
            }
            catch (Exception ex)
            {
                throw new FileNotFoundException(
                    "未找到 Oracle.ManagedDataAccess.dll。请将 DLL 放到 bin/Debug 或配置 OracleDllPath。",
                    dllPath,
                    ex);
            }
        }

        private static void DisposeIfNeeded(object obj)
        {
            if (obj == null)
            {
                return;
            }

            var disposable = obj as IDisposable;
            if (disposable != null)
            {
                disposable.Dispose();
            }
        }

        private static string BuildExecutableSql(string rawSql)
        {
            string sql = rawSql.Trim();
            if (string.IsNullOrWhiteSpace(sql))
            {
                throw new InvalidOperationException("SQL 内容为空。");
            }

            sql = Regex.Replace(sql, @"^\s*/\s*$", string.Empty, RegexOptions.Multiline).Trim();
            bool isAnonymousBlock = Regex.IsMatch(sql, @"^\s*(BEGIN|DECLARE)\b", RegexOptions.IgnoreCase);
            if (isAnonymousBlock)
            {
                return sql;
            }

            bool shouldWrap = sql.Contains(";") || Regex.IsMatch(sql, @"\b(COMMIT|ROLLBACK)\b", RegexOptions.IgnoreCase);
            if (!shouldWrap)
            {
                return sql;
            }

            string body = sql.TrimEnd();
            if (!body.EndsWith(";"))
            {
                body += ";";
            }

            return "BEGIN\r\n" + body + "\r\nEND;";
        }
    }
}
