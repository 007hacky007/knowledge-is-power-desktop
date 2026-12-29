// PS4 native layer replaced by a managed no-op stand-in (desktop port).
namespace UnityEngine.PS4
{
	public sealed class PS4VideoPlayer : object
	{
		internal global::System.IntPtr m_VideoPlayer;
		private static global::UnityEngine.PS4.PS4VideoPlayer.MovieEventDelegate OnMovieEvent;
		private static global::UnityEngine.PS4.PS4VideoPlayer.MovieTimedTextEventDelegate OnMovieTimedTextEvent;
		public PS4VideoPlayer() { }
		~PS4VideoPlayer() { }
		public void Dispose() { }
		private static global::System.IntPtr Create_INTERNAL() { return default; }
		private static void INTERNAL_CALL_Create_INTERNAL(out global::System.IntPtr value) { value = default; }
		public bool Play(string path, global::UnityEngine.PS4.PS4VideoPlayer.Looping loop) { return default; }
		public void Init(global::UnityEngine.PS4.PS4ImageStream lumaTexture, global::UnityEngine.PS4.PS4ImageStream chromaTexture) { }
		public void Update() { }
		public global::UnityEngine.PS4.PS4VideoPlayer.VidState playerState { get { return default; } }
		public global::UnityEngine.PS4.PS4VideoPlayer.Performance PerformanceLevel { set { } }
		public bool clearFrameOnTerminate { set { } }
		public int demuxVideoBufferSize { set { } }
		public int numOutputVideoFrameBuffers { set { } }

		public enum Looping : int
		{
			None = 0,
			Continuous = 1,
		}

		public enum Performance : int
		{
			Default = 0,
			Optimal = 1,
		}

		public enum VidState : int
		{
			STOP = 1,
			READY = 2,
			PLAY = 3,
			PAUSE = 4,
			BUFFERING = 5,
			TIMED_TEXT_DELIVERY = 16,
			WARNING_ID = 32,
			ENCRYPTION = 48,
			DRM_ERROR = 64,
		}

		public struct TextPosition
		{
			public ushort top;
			public ushort left;
			public ushort bottom;
			public ushort right;
		}

		public struct TimedText
		{
			public byte languageCode0;
			public byte languageCode1;
			public byte languageCode2;
			public byte languageCode3;
			public ushort textSize;
			public ushort fontSize;
			public global::UnityEngine.PS4.PS4VideoPlayer.TextPosition position;
		}

		public delegate void MovieEventDelegate(int eventtype);

		public delegate void MovieTimedTextEventDelegate(ulong timestamp, global::UnityEngine.PS4.PS4VideoPlayer.TimedText subs, string text);
	}
}
