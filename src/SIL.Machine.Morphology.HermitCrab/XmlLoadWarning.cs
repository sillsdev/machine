namespace SIL.Machine.Morphology.HermitCrab
{
    /// <summary>
    /// Something <see cref="XmlLanguageLoader"/> skipped or dropped instead of failing the load.
    /// </summary>
    public sealed class XmlLoadWarning
    {
        public XmlLoadWarning(string kind, string id, string reason)
        {
            Kind = kind;
            Id = id;
            Reason = reason;
        }

        /// <summary>The XML element kind skipped, such as <c>NaturalClass</c> or <c>SegmentDefinition</c>.</summary>
        public string Kind { get; }

        /// <summary>The id of the skipped item, or its representations for a skipped definition.</summary>
        public string Id { get; }

        public string Reason { get; }

        public override string ToString()
        {
            return $"{Kind} \"{Id}\": {Reason}";
        }
    }
}
