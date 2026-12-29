// Managed JPEG codec on top of Texture2D.LoadImage / EncodeToJPG, used by the PS4JpegDec / PS4JpegEnc stand-ins.
namespace Wish.Core
{
	internal static class PortJpeg
	{
		internal sealed class Image
		{
			public int width;
			public int height;
			public byte[] rgbaTopDown;
		}

		[global::System.ThreadStatic]
		internal static Image s_parsed;

		public static Image Decode(byte[] data, int size)
		{
			if (data == null || size <= 0 || size > data.Length) { return null; }
			byte[] copy = new byte[size];
			global::System.Array.Copy(data, copy, size);
			return PortMainThread.Run(delegate
			{
				global::UnityEngine.Texture2D tex = new global::UnityEngine.Texture2D(2, 2, global::UnityEngine.TextureFormat.RGBA32, false);
				try
				{
					if (!global::UnityEngine.ImageConversion.LoadImage(tex, copy, false)) { return null; }
					global::UnityEngine.Color32[] px = tex.GetPixels32();
					Image img = new Image { width = tex.width, height = tex.height, rgbaTopDown = new byte[tex.width * tex.height * 4] };
					for (int y = 0; y < img.height; y++)
					{
						int src = (img.height - 1 - y) * img.width;
						int dst = y * img.width * 4;
						for (int x = 0; x < img.width; x++)
						{
							global::UnityEngine.Color32 c = px[src + x];
							img.rgbaTopDown[dst++] = c.r; img.rgbaTopDown[dst++] = c.g; img.rgbaTopDown[dst++] = c.b; img.rgbaTopDown[dst++] = 255;
						}
					}
					return img;
				}
				finally { global::UnityEngine.Object.Destroy(tex); }
			});
		}

		// pixelFormat: 0 = RGBA, 1 = BGRA, 11 = Y8 greyscale. Returns false for formats the game does not use.
		public static byte[] Encode(byte[] pixels, int width, int height, int pixelFormat, int quality)
		{
			int bpp = pixelFormat == 11 ? 1 : 4;
			if (pixels == null || width <= 0 || height <= 0 || (pixelFormat != 0 && pixelFormat != 1 && pixelFormat != 11) || pixels.Length < width * height * bpp) { return null; }
			return PortMainThread.Run(delegate
			{
				global::UnityEngine.Texture2D tex = new global::UnityEngine.Texture2D(width, height, global::UnityEngine.TextureFormat.RGBA32, false);
				try
				{
					global::UnityEngine.Color32[] px = new global::UnityEngine.Color32[width * height];
					for (int y = 0; y < height; y++)
					{
						for (int x = 0; x < width; x++)
						{
							int s = (y * width + x) * bpp;
							global::UnityEngine.Color32 c;
							if (bpp == 1) { c = new global::UnityEngine.Color32(pixels[s], pixels[s], pixels[s], 255); }
							else if (pixelFormat == 0) { c = new global::UnityEngine.Color32(pixels[s], pixels[s + 1], pixels[s + 2], 255); }
							else { c = new global::UnityEngine.Color32(pixels[s + 2], pixels[s + 1], pixels[s], 255); }
							px[(height - 1 - y) * width + x] = c;
						}
					}
					tex.SetPixels32(px);
					tex.Apply(false);
					return global::UnityEngine.ImageConversion.EncodeToJPG(tex, quality);
				}
				finally { global::UnityEngine.Object.Destroy(tex); }
			});
		}
	}
}
