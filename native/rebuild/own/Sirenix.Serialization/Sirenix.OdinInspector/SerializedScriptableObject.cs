// Port's own stand-in for the base class of the credits assets: keeps the serialized data as Unity loads it.
namespace Sirenix.OdinInspector
{
    public abstract class SerializedScriptableObject : UnityEngine.ScriptableObject,
        UnityEngine.ISerializationCallbackReceiver, Sirenix.Serialization.ISupportsPrefabSerialization
    {
        [UnityEngine.SerializeField] Sirenix.Serialization.SerializationData serializationData;

        Sirenix.Serialization.SerializationData Sirenix.Serialization.ISupportsPrefabSerialization.SerializationData
        {
            get { return serializationData; }
        }

        void UnityEngine.ISerializationCallbackReceiver.OnAfterDeserialize() { OnAfterDeserialize(); }
        void UnityEngine.ISerializationCallbackReceiver.OnBeforeSerialize() { }

        protected virtual void OnAfterDeserialize() { }
    }
}
