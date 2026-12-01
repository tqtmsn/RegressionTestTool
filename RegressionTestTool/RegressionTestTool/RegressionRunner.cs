using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Serialization;

namespace RegressionTestTool
{
    internal sealed class RegressionRunner
    {
        private readonly ToolConfig _config;
        private readonly OracleSqlExecutor _sqlExecutor;

        public RegressionRunner(ToolConfig config)
        {
            _config = config;
            _sqlExecutor = new OracleSqlExecutor(config);
        }

        public void Run()
        {
            string caseListPath = ResolveCaseListPath(_config.AreaRootPath);
            CaseListConfig caseList = CaseListConfig.Load(caseListPath);
            var cases = caseList.Cases ?? new List<CaseEntry>();

            Console.WriteLine("Area: " + _config.Area);
            Console.WriteLine("Case List: " + caseListPath);
            Console.WriteLine("Total TestCase: " + cases.Count);
            Console.WriteLine(new string('=', 80));

            int passedCases = 0;
            using (var csv = new CsvResultWriter(_config.ResultCsvPath))
            using (var rvClient = new RvClient(_config))
            {
                for (int i = 0; i < cases.Count; i++)
                {
                    CaseEntry caseEntry = cases[i];
                    bool casePassed = RunCase(caseEntry, i + 1, cases.Count, csv, rvClient);
                    if (casePassed)
                    {
                        passedCases++;
                    }

                    Console.WriteLine("{0}: {1},End ..... Case Seq: {2}/{3} -- Passed: {4}",
                        _config.Area,
                        caseEntry.Name,
                        i + 1,
                        cases.Count,
                        passedCases);
                    Console.WriteLine(new string('=', 80));
                }
            }

            Console.WriteLine("CSV Result: " + _config.ResultCsvPath);
            Console.WriteLine("Finished. Passed Case: {0}/{1}", passedCases, cases.Count);
        }

        private bool RunCase(CaseEntry caseEntry, int caseSeq, int totalCaseCount, CsvResultWriter csv, RvClient rvClient)
        {
            DateTime caseStart = DateTime.Now;
            Console.WriteLine("{0:yyyy-MM-dd HH:mm:ss} {1} Start ..... Case Seq: {2}/{3}",
                caseStart,
                caseEntry.Name,
                caseSeq,
                totalCaseCount);

            string caseDir = ResolveCaseDirectory(_config.AreaRootPath, caseEntry);
            string caseConfigPath = Path.Combine(caseDir, string.IsNullOrWhiteSpace(caseEntry.ConfigFile) ? "CaseConfig.xml" : caseEntry.ConfigFile);

            if (!File.Exists(caseConfigPath))
            {
                string details = "CaseConfig not found: " + caseConfigPath;
                PrintFailure(details);
                csv.WriteRow(DateTime.Now, _config.Area, caseEntry.Name, "Case", "Config", caseConfigPath, string.Empty, "Failed", 0, details);
                return false;
            }

            CaseConfig caseConfig = CaseConfig.Load(caseConfigPath);
            List<string> missingFiles = ValidateCaseFiles(caseDir, caseConfig);
            if (missingFiles.Count > 0)
            {
                string details = "Missing files: " + string.Join(" | ", missingFiles);
                PrintFailure(details);
                csv.WriteRow(DateTime.Now, _config.Area, caseEntry.Name, "Case", "Validation", caseConfigPath, string.Empty, "Failed", 0, details);
                return false;
            }

            bool casePassed = true;

            var steps = (caseConfig.StepDetails ?? new List<StepDetailConfig>())
                .OrderBy(x => x.Step)
                .ToList();

            for (int idx = 0; idx < steps.Count; idx++)
            {
                StepDetailConfig step = steps[idx];
                int currentStepNumber = step.Step > 0 ? step.Step : idx + 1;

                if (!string.IsNullOrWhiteSpace(caseConfig.SetupSqlsFile))
                {
                    bool setupOk = ExecuteFileStep(
                        caseEntry.Name,
                        currentStepNumber,
                        caseDir,
                        caseConfig.SetupSqlsFile,
                        null,
                        csv,
                        rvClient,
                        stageLabel: "Setup");
                    casePassed = casePassed && setupOk;
                    if (!setupOk)
                    {
                        continue;
                    }
                }

                bool stepOk = ExecuteFileStep(
                    caseEntry.Name,
                    currentStepNumber,
                    caseDir,
                    step.InputFile,
                    step.OutputFile,
                    csv,
                    rvClient,
                    stageLabel: "Step");

                casePassed = casePassed && stepOk;

                if (step.Waiting && step.WaitingTime > 0)
                {
                    Thread.Sleep(step.WaitingTime * 1000);
                }
            }

            return casePassed;
        }

        private bool ExecuteFileStep(
            string caseName,
            int stepNumber,
            string caseDir,
            string inputFile,
            string outputFile,
            CsvResultWriter csv,
            RvClient rvClient,
            string stageLabel)
        {
            string inputPath = Path.Combine(caseDir, inputFile ?? string.Empty);
            string outputPath = string.IsNullOrWhiteSpace(outputFile) ? null : Path.Combine(caseDir, outputFile);
            string type = Path.GetExtension(inputPath).Equals(".sql", StringComparison.OrdinalIgnoreCase) ? "SQL" : "XML";

            Console.WriteLine("{0} {1}, {2}, {3}", stageLabel, stepNumber, type, Path.GetFileName(inputPath));

            DateTime timestamp = DateTime.Now;
            var sw = Stopwatch.StartNew();
            string actual = string.Empty;
            bool passed;

            try
            {
                if (type == "SQL")
                {
                    string sql = File.ReadAllText(inputPath);
                    actual = _sqlExecutor.Execute(sql);
                }
                else
                {
                    string xml = File.ReadAllText(inputPath);
                    RvMessageModel model = DeserializeRvXml(xml);
                    bool waitReply = RequiresReply(model);
                    actual = rvClient.SendXml(xml, waitReply);
                }

                passed = CompareIfNeeded(actual, outputPath, out string compareDetails);
                sw.Stop();

                if (passed)
                {
                    PrintSuccess(string.Format("OK, {0:F6} s", sw.Elapsed.TotalSeconds));
                }
                else
                {
                    PrintFailure(string.Format("Failed, {0:F6} s", sw.Elapsed.TotalSeconds));
                    PrintActual(actual);
                }

                csv.WriteRow(timestamp,
                    _config.Area,
                    caseName,
                    stageLabel + "-" + stepNumber,
                    type,
                    Path.GetFileName(inputPath),
                    Path.GetFileName(outputPath ?? string.Empty),
                    passed ? "Passed" : "Failed",
                    sw.ElapsedMilliseconds,
                    passed ? "OK" : (compareDetails + Environment.NewLine + "Actual=" + (actual ?? string.Empty)));
                return passed;
            }
            catch (Exception ex)
            {
                sw.Stop();
                PrintFailure(string.Format("Exception, {0:F6} s", sw.Elapsed.TotalSeconds));
                PrintActual(ex.Message);
                csv.WriteRow(timestamp,
                    _config.Area,
                    caseName,
                    stageLabel + "-" + stepNumber,
                    type,
                    Path.GetFileName(inputPath),
                    Path.GetFileName(outputPath ?? string.Empty),
                    "Failed",
                    sw.ElapsedMilliseconds,
                    ex.ToString());
                return false;
            }
        }

        private static bool CompareIfNeeded(string actual, string expectedFilePath, out string details)
        {
            if (string.IsNullOrWhiteSpace(expectedFilePath))
            {
                details = "No expected file";
                return true;
            }

            string expected = File.ReadAllText(expectedFilePath);
            bool equal = string.Equals(actual ?? string.Empty, expected ?? string.Empty, StringComparison.Ordinal);
            details = equal ? "StrictEquals" : "StrictEqualsMismatch";
            return equal;
        }

        private static bool RequiresReply(RvMessageModel model)
        {
            if (model == null || model.Header == null)
            {
                throw new InvalidOperationException("XML 中缺少 Header 信息。");
            }

            string messageName = model.Header.MessageName ?? string.Empty;
            return messageName.Equals("R2R_REQ_PARAMDATA", StringComparison.OrdinalIgnoreCase) ||
                   messageName.Equals("R2R_REQ_PARADATA", StringComparison.OrdinalIgnoreCase);
        }

        private static RvMessageModel DeserializeRvXml(string xml)
        {
            var serializer = new XmlSerializer(typeof(RvMessageModel));
            using (var reader = new StringReader(xml))
            {
                return (RvMessageModel)serializer.Deserialize(reader);
            }
        }

        private static string ResolveCaseListPath(string areaRootPath)
        {
            string caseXml = Path.Combine(areaRootPath, "Case.xml");
            if (File.Exists(caseXml))
            {
                return caseXml;
            }

            string casesXml = Path.Combine(areaRootPath, "Cases.xml");
            if (File.Exists(casesXml))
            {
                return casesXml;
            }

            throw new FileNotFoundException("未找到 Case.xml 或 Cases.xml", areaRootPath);
        }

        private static string ResolveCaseDirectory(string areaRootPath, CaseEntry caseEntry)
        {
            if (Path.IsPathRooted(caseEntry.DataDir))
            {
                return caseEntry.DataDir;
            }

            return Path.GetFullPath(Path.Combine(areaRootPath, caseEntry.DataDir));
        }

        private static List<string> ValidateCaseFiles(string caseDir, CaseConfig caseConfig)
        {
            var missing = new List<string>();
            if (!Directory.Exists(caseDir))
            {
                missing.Add("CaseDir: " + caseDir);
                return missing;
            }

            if (!string.IsNullOrWhiteSpace(caseConfig.SetupSqlsFile))
            {
                string setup = Path.Combine(caseDir, caseConfig.SetupSqlsFile);
                if (!File.Exists(setup))
                {
                    missing.Add(setup);
                }
            }

            var steps = caseConfig.StepDetails ?? new List<StepDetailConfig>();
            for (int i = 0; i < steps.Count; i++)
            {
                StepDetailConfig step = steps[i];
                string input = Path.Combine(caseDir, step.InputFile ?? string.Empty);
                if (string.IsNullOrWhiteSpace(step.InputFile) || !File.Exists(input))
                {
                    missing.Add("StepInput: " + input);
                }

                if (!string.IsNullOrWhiteSpace(step.OutputFile))
                {
                    string output = Path.Combine(caseDir, step.OutputFile);
                    if (!File.Exists(output))
                    {
                        missing.Add("StepOutput: " + output);
                    }
                }
            }

            return missing;
        }

        private static void PrintSuccess(string line)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(line);
            Console.ResetColor();
        }

        private static void PrintFailure(string line)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(line);
            Console.ResetColor();
        }

        private static void PrintActual(string actual)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Actual:");
            Console.WriteLine(actual);
            Console.ResetColor();
        }
    }
}
