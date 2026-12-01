using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace RegressionTestTool
{
    [XmlRoot("Cases")]
    public sealed class CaseListConfig
    {
        [XmlElement("Case")]
        public List<CaseEntry> Cases { get; set; }

        public static CaseListConfig Load(string filePath)
        {
            var serializer = new XmlSerializer(typeof(CaseListConfig));
            using (var stream = File.OpenRead(filePath))
            {
                return (CaseListConfig)serializer.Deserialize(stream);
            }
        }
    }

    public sealed class CaseEntry
    {
        [XmlAttribute("Name")]
        public string Name { get; set; }

        [XmlAttribute("DataDir")]
        public string DataDir { get; set; }

        [XmlAttribute("ConfigFile")]
        public string ConfigFile { get; set; }
    }
}
