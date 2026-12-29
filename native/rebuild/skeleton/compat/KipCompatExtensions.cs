// Unity 6 replacements for Unity 5.6 APIs that are now obsolete with an error (CS0619).
// Compiled into every assembly by skeleton.py (compat sources) and synced into the Unity project.
internal static class KipCompatExtensions
{
	// Object.GetInstanceID() is an error in Unity 6. The game only uses the value as a unique key, and
	// UnityEngine.Object.GetHashCode() returns a per-object identifier, so it serves the same purpose.
	public static int KipInstanceID(this UnityEngine.Object obj)
	{
		return obj.GetHashCode();
	}
}
