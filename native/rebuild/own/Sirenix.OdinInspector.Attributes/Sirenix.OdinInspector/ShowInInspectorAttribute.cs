// Port's own stand-in for an Odin editor attribute the game code carries; it does nothing.
namespace Sirenix.OdinInspector
{
    [System.AttributeUsage(System.AttributeTargets.All)]
    public sealed class ShowInInspectorAttribute : System.Attribute
    {
    }
}
