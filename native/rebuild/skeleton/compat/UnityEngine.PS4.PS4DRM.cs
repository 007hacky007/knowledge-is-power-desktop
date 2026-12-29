// PS4 native layer replaced by a managed no-op stand-in (desktop port).
namespace UnityEngine.PS4
{
	public sealed class PS4DRM : object
	{
		public static bool ContentFinderOpen(ref global::UnityEngine.PS4.PS4DRM.DrmContentFinder finder) { return default; }
		public static bool ContentFinderClose(ref global::UnityEngine.PS4.PS4DRM.DrmContentFinder finder) { return default; }
		public static bool ContentOpen(string entitlementLabel) { return default; }
		public static bool ContentClose(string mountpoint) { return default; }
		public static bool ContentGetMountPoint(string entitlementLabel, out string mountpoint) { mountpoint = default; return default; }

		public struct DrmContentFinder
		{
			public int serviceLabel;
			private global::System.IntPtr _entitlementLabel;
			public string entitlementLabel { get { return default; } }
		}
	}
}
