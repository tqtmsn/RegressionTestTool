using System;
using System.IO;
using System.Text;

namespace RegressionTestTool
{
    internal sealed class CsvResultWriter : IDisposable
    {
        private readonly StreamWriter _writer;

        public CsvResultWriter(string csvPath)
        {
            string directory = Path.GetDirectoryName(csvPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            _writer = new StreamWriter(csvPath, false, new UTF8Encoding(true));
            _writer.WriteLine("Timestamp,Area,CaseName,Step,Type,InputFile,OutputFile,Status,ElapsedMs,Details");
            _writer.Flush();
        }

        public void WriteRow(
            DateTime timestamp,
            string area,
            string caseName,
            string step,
            string type,
            string inputFile,
            string outputFile,
            string status,
            long elapsedMs,
            string details)
        {
            string[] columns =
            {
                timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                area,
                caseName,
                step,
                type,
                inputFile,
                outputFile,
                status,
                elapsedMs.ToString(),
                details
            };

            for (int i = 0; i < columns.Length; i++)
            {
                if (i > 0)
                {
                    _writer.Write(",");
                }

                _writer.Write(Escape(columns[i] ?? string.Empty));
            }

            _writer.WriteLine();
            _writer.Flush();
        }

        private static string Escape(string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public void Dispose()
        {
            _writer.Dispose();
        }
    }
}
