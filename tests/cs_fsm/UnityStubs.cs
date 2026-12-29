// Just enough of UnityEngine to run the state machine runtime outside Unity.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
	public class SerializeField : Attribute { }
	public class HideInInspector : Attribute { }
	public class Object { public string id; }
	public class ScriptableObject : Object
	{
		public static T CreateInstance<T>() where T : ScriptableObject, new() { return new T(); }
	}
	public class Component : Object
	{
		public GameObject gameObject;
		public T[] GetComponents<T>() { return gameObject.GetComponents<T>(); }
		public T GetComponent<T>() { return gameObject.GetComponents<T>().FirstOrDefault(); }
	}
	public class Behaviour : Component { public bool enabled = true; }
	public class MonoBehaviour : Behaviour { }
	public class GameObject : Object
	{
		public string name = "test";
		public Transform transform = new Transform();
		public bool activeInHierarchy = true;
		public List<Component> components = new List<Component>();
		public T[] GetComponents<T>() { return components.OfType<T>().ToArray(); }
		public T GetComponent<T>() { return components.OfType<T>().FirstOrDefault(); }
		public T[] GetComponentsInChildren<T>() { return GetComponents<T>(); }
	}
	public class Material : Object { }
	public class Texture : Object { }
	public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
	public struct Vector3
	{
		public float x, y, z;
		public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
		public static Vector3 zero { get { return new Vector3(); } }
		public static Vector3 operator *(Vector3 v, float s) { return new Vector3(v.x * s, v.y * s, v.z * s); }
	}
	public struct Vector4 { public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; } }
	public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
	public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } }
	public struct Quaternion { public float x, y, z, w; public Vector3 eulerAngles { get { return new Vector3(x, y, z); } } public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; } }
	public enum WrapMode { Once, Loop, PingPong }
	public enum Space { World, Self }
	public struct Keyframe { public float time, value; }
	public class AnimationCurve
	{
		public object[] m_Curve; // as serialized; only counted
		public Keyframe[] keys; // for the action checks: a straight line between two keys
		public WrapMode postWrapMode;
		public int length { get { return keys.Length; } }
		public Keyframe this[int i] { get { return keys[i]; } }
		public float Evaluate(float t)
		{
			Keyframe a = keys[0], b = keys[keys.Length - 1];
			return a.value + (b.value - a.value) * Math.Max(0, Math.Min(1, (t - a.time) / (b.time - a.time)));
		}
	}
	public class Transform
	{
		public Vector3 position, localPosition, eulerAngles, localEulerAngles, localScale;
		public void Translate(Vector3 v, Space space) { position = new Vector3(position.x + v.x, position.y + v.y, position.z + v.z); }
	}
	public static class Mathf { public static int Max(int a, int b) { return Math.Max(a, b); } }
	public static class Time { public static float deltaTime = 0.1f, unscaledDeltaTime = 0.1f; }
	public static class Debug
	{
		public static List<string> errors = new List<string>();
		public static void LogError(object m) { errors.Add(m.ToString()); }
		public static void LogWarning(object m) { }
	}
	public static class Resources
	{
		public static object globals;
		public static T Load<T>(string name) where T : Object { return (T)globals; }
	}
}
