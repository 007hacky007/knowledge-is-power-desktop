// PS4 native layer replaced by a managed no-op stand-in (desktop port).
namespace UnityEngine.PS4
{
	public sealed class PS4ImageStream : object
	{
		internal global::System.IntPtr m_stream;
		public PS4ImageStream() { }
		~PS4ImageStream() { }
		public void Create(int width, int height, global::UnityEngine.PS4.PS4ImageStream.Type type, int reserved) { }
		private void Destroy_INTERNAL() { }
		private void Create_INTERNAL(int width, int height, int type, int reserved) { }
		public global::UnityEngine.Texture GetTexture() { return default; }
		private global::UnityEngine.Texture GetTexture_INTERNAL() { return default; }

		public enum Type : int
		{
			YUV422 = 1,
			R16 = 2,
			R8 = 3,
			R8G8 = 4,
		}
	}
}
