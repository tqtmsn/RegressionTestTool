using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace RegressionTestTool
{
    [XmlRoot("TestCase")]
    public sealed class CaseConfig
    {
        [XmlElement("CaseName")]
        public string CaseName { get; set; }

        [XmlElement("DataDir")]
        public string DataDir { get; set; }

        [XmlElement("SetupSqlsFile")]
        public string SetupSqlsFile { get; set; }

        [XmlElement("StepDetails")]
        public List<StepDetailConfig> StepDetails { get; set; }

        public static CaseConfig Load(string filePath)
        {
            var serializer = new XmlSerializer(typeof(CaseConfig));
            using (var stream = File.OpenRead(filePath))
            {
                return (CaseConfig)serializer.Deserialize(stream);
            }
        }
    }

    public sealed class StepDetailConfig
    {
        [XmlElement("Step")]
        public int Step { get; set; }

        [XmlElement("Waiting")]
        public bool Waiting { get; set; }

        [XmlElement("WaitingTime")]
        public int WaitingTime { get; set; }

        [XmlElement("StepType")]
        public string StepType { get; set; }

        [XmlElement("InputFile")]
        public string InputFile { get; set; }

        [XmlElement("OutputFile")]
        public string OutputFile { get; set; }
    }
}
