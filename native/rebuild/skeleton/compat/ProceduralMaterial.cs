namespace UnityEngine
{
	// Substance materials were removed in Unity 2018. The game only type-tests against this class, and no
	// object is ever of this type in Unity 6, so an empty subclass keeps those tests compiling (they are false).
	public sealed class ProceduralMaterial : Material
	{
		private ProceduralMaterial() : base((Shader)null) { }
	}
}
