// Port's own stand-in: the two serialized members of an Odin asset that the credits reader needs.
namespace Sirenix.Serialization
{
    [System.Serializable]
    public struct SerializationData
    {
        public byte[] SerializedBytes;
        public System.Collections.Generic.List<UnityEngine.Object> ReferencedUnityObjects;
    }
}
