// Port's own stand-in for Odin's serialization marker; KipPort.KipOdinCredits reads the data itself.
namespace Sirenix.Serialization
{
    [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
    public sealed class OdinSerializeAttribute : System.Attribute
    {
    }
}
