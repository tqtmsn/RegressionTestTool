using System.Xml.Serialization;

namespace RegressionTestTool
{
    [XmlRoot("Message")]
    public sealed class RvMessageModel
    {
        [XmlElement("Header")]
        public RvMessageHeader Header { get; set; }

        [XmlElement("Body")]
        public RvMessageBody Body { get; set; }

        [XmlElement("Return")]
        public RvMessageReturn Return { get; set; }
    }

    public sealed class RvMessageHeader
    {
        [XmlElement("MESSAGENAME")]
        public string MessageName { get; set; }

        [XmlElement("FROMSUBJECT")]
        public string FromSubject { get; set; }

        [XmlElement("TOSUBJECT")]
        public string ToSubject { get; set; }

        [XmlElement("TRANSACTIONID")]
        public string TransactionId { get; set; }
    }

    public sealed class RvMessageBody
    {
    }

    public sealed class RvMessageReturn
    {
        [XmlElement("RETURNCODE")]
        public string ReturnCode { get; set; }

        [XmlElement("RETURNMESSAGE")]
        public string ReturnMessage { get; set; }
    }
}
