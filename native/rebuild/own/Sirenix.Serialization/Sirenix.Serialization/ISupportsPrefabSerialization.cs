// Port's own stand-in: how the game code reaches an Odin asset's raw data.
namespace Sirenix.Serialization
{
    public interface ISupportsPrefabSerialization
    {
        SerializationData SerializationData { get; }
    }
}
