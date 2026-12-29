// The port's own code: the game's usage reporting is off, and its server address and keys are not kept.
public class ProjectTelemetryConfig
{
	public static readonly bool enabled = false;
	public static readonly bool gzipCompress = false;
	public static readonly float errorCooldownSec = 30f;
	public static readonly string url = "";
	public static readonly string apiKey = "";
	public static readonly string secret = "";
	public static readonly string issuerID = "";
	public static readonly string gameID = "";
	public static readonly string contentType = "";
	public static readonly string contentEncodingGZip = "";
	public static readonly string schemaID = "";
	public static int maxUncompressedSizeBytes = 10240;
	public static int gzipBufferSizeBytes = 11276;
	public static readonly string titleName = "KIP";
	public static readonly bool logVerbose = false;
	public static readonly bool editorWriteToFile = false;
}
