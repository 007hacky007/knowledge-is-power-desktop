// Port's own description of a sound file handed to an event at post time (commentary).
public class AkExternalSourceInfo
{
    public uint iExternalSrcCookie { get; set; }
    public string szFile { get; set; }
    public uint idCodec { get; set; }
}
