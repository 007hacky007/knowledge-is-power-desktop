// The few UnityEngine members PortMainThread.cs needs, so it runs outside Unity.
namespace UnityEngine
{
    public enum RuntimeInitializeLoadType { BeforeSceneLoad }
    public enum HideFlags { HideAndDontSave }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : System.Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }
    public class Object
    {
        public HideFlags hideFlags;
        public static void DontDestroyOnLoad(Object o) { }
    }
    public class MonoBehaviour : Object { }
    public class GameObject : Object
    {
        public GameObject(string name) { }
        public void AddComponent<T>() { }
    }
    public static class Debug
    {
        public static int Warnings, Exceptions;
        public static void LogWarning(object m) { Warnings++; }
        public static void LogException(System.Exception e) { Exceptions++; }
    }
}
