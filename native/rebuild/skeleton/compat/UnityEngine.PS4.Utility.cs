// PS4 native layer replaced by a managed no-op stand-in (desktop port).
namespace UnityEngine.PS4
{
	public sealed class Utility : object
	{
		public Utility() { }
		public static bool GetSystemServiceStatusFlag(global::UnityEngine.PS4.Utility.SystemServiceFlag flagindex) { return default; }
		public static int GetApplicationParameter(int id) { return default; }
		public static int GetSystemOverridesBGM() { return default; }
		public static global::UnityEngine.PS4.Utility.VideoOutDeviceCapability GetVideoOutDeviceCapability(int PortHandle) { return default; }
		public static int GetRequestedVideoOutMode(out global::UnityEngine.PS4.Utility.VideoOutMode mode) { mode = default; return default; }
		public static int SetRequestedVideoOutMode(int handle, ref global::UnityEngine.PS4.Utility.VideoOutMode mode) { return default; }
		public static int GetVideoOutResolutionStatus(int handle, out global::UnityEngine.PS4.Utility.VideoOutResolutionStatus status) { status = default; return default; }
		public static global::UnityEngine.PS4.Utility.SystemServiceRenderingMode GetSystemServiceRenderingMode() { return default; }
		public static void SetSystemServiceRenderingMode(global::UnityEngine.PS4.Utility.SystemServiceRenderingMode renderingMode) { }
		public static void HideStartupImage() { }
		public static int RemoteplayApprove() { return default; }
		public static int RemoteplayProhibit() { return default; }
		public static int RemoteplayProhibitStreaming(global::UnityEngine.PS4.Utility.SceRemoteplayStreamingProhibition mode) { return default; }
		public static int RemoteplayGetConnectionStatus(int userId, out global::UnityEngine.PS4.Utility.RemoteplayConnectionStatus status) { status = default; return default; }
		public static void SetMemoryTickerOutput(bool val) { }
		public static void SetFPSTickerOutput(bool val) { }
		public static int ExitAndStartNewProject(string newExecutablePath, string newExecutableArguments) { return default; }
		public static string GetFileSystemRoot() { return string.Empty; }
		public static string GetLauncherPath() { return default; }
		public static string GetLauncherArguments() { return default; }
		public static int SetFileSystemOverlay(string src, string dst, int type, int order) { return default; }
		private static void FireSystemServiceEvent(int eventType) { }
		public static int RazorCpuStopCapture() { return default; }
		public static int RazorCpuStartCapture() { return default; }
		private static void FireSystemServiceFlagEvent(int flagIndex, int newValue) { }
		public static string titleId { get { return default; } }
		public static string serviceId { get { return default; } }
		public static int bootAttribute { get { return default; } }
		public static bool isSystemUiOverlaid { get { return default; } }
		public static bool isInBackgroundExecution { get { return default; } }
		public static global::UnityEngine.PS4.Utility.KernelCpuMode cpuMode { get { return default; } }
		public static bool neoMode { get { return default; } }
		public static global::UnityEngine.PS4.Utility.SystemLanguage systemLanguage { get { return FromDesktopLanguage(global::UnityEngine.Application.systemLanguage); } }
		private static global::UnityEngine.PS4.Utility.SystemLanguage FromDesktopLanguage(global::UnityEngine.SystemLanguage language)
		{
			switch (language)
			{
				case global::UnityEngine.SystemLanguage.Japanese: return SystemLanguage.JAPANESE;
				case global::UnityEngine.SystemLanguage.French: return SystemLanguage.FRENCH;
				case global::UnityEngine.SystemLanguage.Spanish: return SystemLanguage.SPANISH;
				case global::UnityEngine.SystemLanguage.German: return SystemLanguage.GERMAN;
				case global::UnityEngine.SystemLanguage.Italian: return SystemLanguage.ITALIAN;
				case global::UnityEngine.SystemLanguage.Dutch: return SystemLanguage.DUTCH;
				case global::UnityEngine.SystemLanguage.Portuguese: return SystemLanguage.PORTUGUESE_PT;
				case global::UnityEngine.SystemLanguage.Russian: return SystemLanguage.RUSSIAN;
				case global::UnityEngine.SystemLanguage.Korean: return SystemLanguage.KOREAN;
				case global::UnityEngine.SystemLanguage.ChineseTraditional: return SystemLanguage.CHINESE_T;
				case global::UnityEngine.SystemLanguage.Chinese:
				case global::UnityEngine.SystemLanguage.ChineseSimplified: return SystemLanguage.CHINESE_S;
				case global::UnityEngine.SystemLanguage.Finnish: return SystemLanguage.FINNISH;
				case global::UnityEngine.SystemLanguage.Swedish: return SystemLanguage.SWEDISH;
				case global::UnityEngine.SystemLanguage.Danish: return SystemLanguage.DANISH;
				case global::UnityEngine.SystemLanguage.Norwegian: return SystemLanguage.NORWEGIAN;
				case global::UnityEngine.SystemLanguage.Polish: return SystemLanguage.POLISH;
				case global::UnityEngine.SystemLanguage.Turkish: return SystemLanguage.TURKISH;
				case global::UnityEngine.SystemLanguage.Arabic: return SystemLanguage.ARABIC;
				default: return SystemLanguage.ENGLISH_US;
			}
		}
		public static uint sdkVersion { get { return default; } }
		public static int initialUserId { get { return default; } }
		public static int primaryUserId { get { return default; } set { } }
		public static float systemServiceDisplaySafeAreaRatio { get { return default; } }
		public static int videoOutPortHandle { get { return default; } }
		public static long gpuCoreClockFrequency { get { return default; } }
		public static int numShaderEngines { get { return default; } }
		public static int numTccUnits { get { return default; } }
		public static int numIaUnits { get { return default; } }
		public static int videoOutFullWidth { get { return default; } }
		public static int videoOutFullHeight { get { return default; } }
		public static int videoOutPaneWidth { get { return default; } }
		public static int videoOutPaneHeight { get { return default; } }
		public static global::UnityEngine.PS4.Utility.VideoOutPixelFormat videoOutPixelFormat { get { return default; } set { } }
		public static long TemporaryDataAvailableSpace { get { return default; } }
		public static long PersistantDataAvailableSpace { get { return default; } }
		public static event global::UnityEngine.PS4.Utility.SystemServiceEventDelegate onSystemServiceEvent;
		public static event global::UnityEngine.PS4.Utility.SystemServiceFlagEventDelegate onSystemServiceFlagEvent;

		public enum SystemServiceFlag : int
		{
			SystemUiOverlaid = 0,
			InBackgroundExecution = 1,
			CpuMode7CpuNormal = 2,
			GameLiveStreamingOnAir = 3,
			OutOfVrPlayArea = 4,
		}

		public enum KernelCpuMode : int
		{
			KERNEL_CPUMODE_6CPU = 0,
			KERNEL_CPUMODE_7CPU_LOW = 1,
			KERNEL_CPUMODE_7CPU_NORMAL = 5,
		}

		public enum SystemLanguage : int
		{
			JAPANESE = 0,
			ENGLISH_US = 1,
			FRENCH = 2,
			SPANISH = 3,
			GERMAN = 4,
			ITALIAN = 5,
			DUTCH = 6,
			PORTUGUESE_PT = 7,
			RUSSIAN = 8,
			KOREAN = 9,
			CHINESE_T = 10,
			CHINESE_S = 11,
			FINNISH = 12,
			SWEDISH = 13,
			DANISH = 14,
			NORWEGIAN = 15,
			POLISH = 16,
			PORTUGUESE_BR = 17,
			ENGLISH_GB = 18,
			TURKISH = 19,
			SPANISH_LA = 20,
			ARABIC = 21,
			FRENCH_CA = 22,
		}

		public enum VideoOutDeviceCapability : int
		{
			YUV = 1,
			XVYCC = 2,
			S3DFramePacking59_94hz = 4,
			VRView59_94hz = 16,
			VRView119_88hz = 32,
			VRView89_91hz = 64,
			BT2020_PQ = 128,
		}

		public enum VideoOutSignalEncoding : byte
		{
			Unknown = (byte)0,
			RGB444 = (byte)1,
			YUV444 = (byte)2,
			YUV422 = (byte)3,
			Any = (byte)255,
		}

		public enum VideoOutSignalRange : byte
		{
			Unknown = (byte)0,
			Limited = (byte)1,
			Full = (byte)2,
			Any = (byte)255,
		}

		public enum VideoOutColorimetry : byte
		{
			Unknown = (byte)0,
			SRGB = (byte)1,
			CERGB = (byte)2,
			YCBCR = (byte)3,
			YCBCR601 = (byte)4,
			YCBCR709 = (byte)5,
			XVYCC = (byte)6,
			XVYCC601 = (byte)7,
			XVYCC709 = (byte)8,
			BT2020 = (byte)9,
			RGB2020 = (byte)10,
			YCBCR2020 = (byte)11,
			BT2020_PQ = (byte)12,
			RGB2020_PQ = (byte)13,
			YCBCR2020_PQ = (byte)14,
			Any = (byte)255,
		}

		public enum VideoOutColorDepth : byte
		{
			DepthUnknown = (byte)0,
			Depth24BPP = (byte)24,
			Depth30BPP = (byte)30,
			Depth36BPP = (byte)36,
			DepthAny = (byte)255,
		}

		public enum VideoOutRefreshRate : ulong
		{
			RateUnknown = 0UL,
			Rate23_98hz = 1UL,
			Rate50hz = 2UL,
			Rate59_94hz = 3UL,
			Rate89_91hz = 35UL,
			Rate119_88hz = 13UL,
			RateAny = 18446744073709551615UL,
		}

		public enum VideoOutResolution : ulong
		{
			ResolutionUnknown = 0UL,
			Resolution480I = 1UL,
			Resolution480IWidescreen = 2UL,
			Resolution576I = 3UL,
			Resolution576IWidescreen = 4UL,
			Resolution480P = 5UL,
			Resolution480PWidescreen = 6UL,
			Resolution576P = 7UL,
			Resolution576PWidescreen = 8UL,
			Resolution720P = 9UL,
			Resolution1080I = 10UL,
			Resolution1080P = 11UL,
			Resolution720PS3DFramePacking = 160UL,
			Resolution1080PVRView = 225UL,
			ResolutionAnyS3D = 18446744071595622399UL,
			ResolutionAnyVRView = 18446744072669364223UL,
			ResolutionAny = 18446744073709551615UL,
		}

		public enum VideoOutContentType : byte
		{
			Unknown = (byte)0,
			Graphics = (byte)1,
			Photo = (byte)2,
			Cinema = (byte)3,
			Game = (byte)4,
			Any = (byte)255,
		}

		public enum SystemServiceRenderingMode : int
		{
			Base = 0,
			NeoHighResolution = 1,
			NeoEnhancedFullHD = 2,
			NeoFullHD = 3,
		}

		public enum VideoOutPixelFormat : int
		{
			Regular = 0,
			ExtendedAccuracy = 1,
			SuperAccuracy = 2,
			HDR = 3,
		}

		public struct VideoOutMode
		{
			public int size;
			public global::UnityEngine.PS4.Utility.VideoOutSignalEncoding signalEncoding;
			public global::UnityEngine.PS4.Utility.VideoOutSignalRange signalRange;
			public global::UnityEngine.PS4.Utility.VideoOutColorimetry colorimetry;
			public global::UnityEngine.PS4.Utility.VideoOutColorDepth depth;
			public global::UnityEngine.PS4.Utility.VideoOutRefreshRate refreshRate;
			public global::UnityEngine.PS4.Utility.VideoOutResolution resolution;
			public global::UnityEngine.PS4.Utility.VideoOutContentType contentType;
		}

		public struct VideoOutResolutionStatus
		{
			public uint fullWidth;
			public uint fullHeight;
			public uint paneWidth;
			public uint paneHeight;
			public global::UnityEngine.PS4.Utility.VideoOutRefreshRate refreshRate;
			public float screenSizeInInch;
			public ushort flags;
		}

		public enum SceRemoteplayStreamingProhibition : int
		{
			OFF = 0,
			ON = 1,
		}

		public enum RemoteplayConnectionStatus : int
		{
			DISCONNECT = 0,
			CONNECT = 1,
		}

		public enum sceSystemServiceEventType : int
		{
			ON_RESUME = 268435456,
			GAME_LIVE_STREAMING_STATUS_UPDATE = 268435457,
			SESSION_INVITATION = 268435458,
			ENTITLEMENT_UPDATE = 268435459,
			GAME_CUSTOM_DATA = 268435460,
			DISPLAY_SAFE_AREA_UPDATE = 268435461,
			URL_OPEN = 268435462,
			LAUNCH_APP = 268435463,
			APP_LAUNCH_LINK = 268435464,
			ADDCONTENT_INSTALL = 268435465,
			RESET_VR_POSITION = 268435466,
			JOIN_EVENT = 268435467,
			PLAYGO_LOCUS_UPDATE = 268435468,
			OPEN_SHARE_MENU = 805306368,
		}

		public delegate void SystemServiceEventDelegate(global::UnityEngine.PS4.Utility.sceSystemServiceEventType type);

		public delegate void SystemServiceFlagEventDelegate(global::UnityEngine.PS4.Utility.SystemServiceFlag flagindex, bool newValue);
	}
}
