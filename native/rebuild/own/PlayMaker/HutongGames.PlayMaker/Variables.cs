// The port's own code: the named values a state machine and its actions share (stand-in for PlayMaker's variables).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	[Serializable]
	public class NamedVariable
	{
		[SerializeField] private bool useVariable;
		[SerializeField] private string name = "";

		public bool UseVariable { get { return useVariable; } set { useVariable = value; } }
		public string Name { get { return name; } set { name = value; } }
		/// <summary>"None" in the editor: the action should leave this input or output alone.</summary>
		public bool IsNone { get { return useVariable && string.IsNullOrEmpty(name); } }
		/// <summary>Refers to a variable of the state machine or a global one, by name.</summary>
		public bool UsesVariable { get { return useVariable && !string.IsNullOrEmpty(name); } }
		public virtual object RawValue { get { return null; } set { } }
	}

	[Serializable]
	public class FsmFloat : NamedVariable
	{
		[SerializeField] private float value;
		public float Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = Convert.ToSingle(value); } }
		public static implicit operator FsmFloat(float v) { return new FsmFloat { value = v }; }
	}

	[Serializable]
	public class FsmInt : NamedVariable
	{
		[SerializeField] private int value;
		public int Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = Convert.ToInt32(value); } }
		public static implicit operator FsmInt(int v) { return new FsmInt { value = v }; }
	}

	[Serializable]
	public class FsmBool : NamedVariable
	{
		[SerializeField] private bool value;
		public bool Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = Convert.ToBoolean(value); } }
		public static implicit operator FsmBool(bool v) { return new FsmBool { value = v }; }
	}

	[Serializable]
	public class FsmString : NamedVariable
	{
		[SerializeField] private string value = "";
		public string Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = value as string; } }
		public static implicit operator FsmString(string v) { return new FsmString { value = v }; }
	}

	[Serializable]
	public class FsmVector2 : NamedVariable
	{
		[SerializeField] private Vector2 value;
		public Vector2 Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = (Vector2)value; } }
	}

	[Serializable]
	public class FsmVector3 : NamedVariable
	{
		[SerializeField] private Vector3 value;
		public Vector3 Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = (Vector3)value; } }
	}

	[Serializable]
	public class FsmColor : NamedVariable
	{
		[SerializeField] private Color value;
		public Color Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = (Color)value; } }
	}

	[Serializable]
	public class FsmRect : NamedVariable
	{
		[SerializeField] private Rect value;
		public Rect Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = (Rect)value; } }
	}

	[Serializable]
	public class FsmQuaternion : NamedVariable
	{
		[SerializeField] private Quaternion value;
		public Quaternion Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = (Quaternion)value; } }
	}

	[Serializable]
	public class FsmGameObject : NamedVariable
	{
		[SerializeField] private GameObject value;
		public GameObject Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = value as GameObject; } }
		public static implicit operator FsmGameObject(GameObject v) { return new FsmGameObject { value = v }; }
	}

	[Serializable]
	public class FsmObject : NamedVariable
	{
		[SerializeField] private string typeName;
		[SerializeField] private UnityEngine.Object value;
		public string TypeName { get { return typeName; } set { typeName = value; } }
		public UnityEngine.Object Value { get { return value; } set { this.value = value; } }
		public override object RawValue { get { return value; } set { this.value = value as UnityEngine.Object; } }
	}

	[Serializable]
	public class FsmMaterial : FsmObject
	{
		public new Material Value { get { return base.Value as Material; } set { base.Value = value; } }
	}

	[Serializable]
	public class FsmTexture : FsmObject
	{
		public new Texture Value { get { return base.Value as Texture; } set { base.Value = value; } }
	}

	/// <summary>PlayMaker's numbering of variable types, as serialized in arrays and FsmVar.</summary>
	public enum VariableType
	{
		Unknown = -1, Float, Int, Bool, GameObject, String, Vector2, Vector3, Color, Rect, Material, Texture, Quaternion,
		Object, Array, Enum
	}

	[Serializable]
	public class FsmArray : NamedVariable
	{
		[SerializeField] private VariableType type;
		[SerializeField] private float[] floatValues;
		[SerializeField] private int[] intValues;
		[SerializeField] private bool[] boolValues;
		[SerializeField] private string[] stringValues;
		[SerializeField] private Vector4[] vector4Values;
		[SerializeField] private UnityEngine.Object[] objectReferences;

		public int Length
		{
			get
			{
				Array a = Storage();
				return a == null ? 0 : a.Length;
			}
		}

		private Array Storage()
		{
			switch (type)
			{
				case VariableType.Float: return floatValues;
				case VariableType.Int:
				case VariableType.Enum: return intValues;
				case VariableType.Bool: return boolValues;
				case VariableType.String: return stringValues;
				case VariableType.Vector2:
				case VariableType.Vector3:
				case VariableType.Color:
				case VariableType.Rect:
				case VariableType.Quaternion: return vector4Values;
				default: return objectReferences;
			}
		}

		public object Get(int i)
		{
			object v = Storage().GetValue(i);
			if (!(v is Vector4)) return v;
			Vector4 q = (Vector4)v;
			switch (type)
			{
				case VariableType.Vector2: return new Vector2(q.x, q.y);
				case VariableType.Vector3: return new Vector3(q.x, q.y, q.z);
				case VariableType.Color: return new Color(q.x, q.y, q.z, q.w);
				case VariableType.Rect: return new Rect(q.x, q.y, q.z, q.w);
				default: return new Quaternion(q.x, q.y, q.z, q.w);
			}
		}

		public void Set(int i, object v)
		{
			if (v is Vector2) { Vector2 a = (Vector2)v; v = new Vector4(a.x, a.y, 0, 0); }
			else if (v is Vector3) { Vector3 a = (Vector3)v; v = new Vector4(a.x, a.y, a.z, 0); }
			else if (v is Color) { Color a = (Color)v; v = new Vector4(a.r, a.g, a.b, a.a); }
			else if (v is Rect) { Rect a = (Rect)v; v = new Vector4(a.x, a.y, a.width, a.height); }
			else if (v is Quaternion) { Quaternion a = (Quaternion)v; v = new Vector4(a.x, a.y, a.z, a.w); }
			Storage().SetValue(v, i);
		}

		public void Resize(int n)
		{
			Array.Resize(ref floatValues, n);
			Array.Resize(ref intValues, n);
			Array.Resize(ref boolValues, n);
			Array.Resize(ref stringValues, n);
			Array.Resize(ref vector4Values, n);
			Array.Resize(ref objectReferences, n);
		}
	}

	/// <summary>A value of any type: a reference to a variable by name, or a literal.</summary>
	[Serializable]
	public class FsmVar
	{
		public string variableName;
		public bool useVariable;
		public VariableType type;
		public float floatValue;
		public int intValue;
		public bool boolValue;
		public string stringValue;
		public Vector4 vector4Value;
		public UnityEngine.Object objectReference;
		[NonSerialized] public NamedVariable namedVar;

		public object GetValue()
		{
			if (namedVar != null) return namedVar.RawValue;
			switch (type)
			{
				case VariableType.Float: return floatValue;
				case VariableType.Int: return intValue;
				case VariableType.Bool: return boolValue;
				case VariableType.String: return stringValue;
				case VariableType.Vector2: return new Vector2(vector4Value.x, vector4Value.y);
				case VariableType.Vector3: return new Vector3(vector4Value.x, vector4Value.y, vector4Value.z);
				case VariableType.Color: return new Color(vector4Value.x, vector4Value.y, vector4Value.z, vector4Value.w);
				case VariableType.Quaternion: return new Quaternion(vector4Value.x, vector4Value.y, vector4Value.z, vector4Value.w);
				default: return objectReference;
			}
		}

		public void SetValue(object v)
		{
			if (namedVar != null) namedVar.RawValue = v;
		}
	}

	[Serializable]
	public class FsmVariables
	{
		[SerializeField] private FsmFloat[] floatVariables = new FsmFloat[0];
		[SerializeField] private FsmInt[] intVariables = new FsmInt[0];
		[SerializeField] private FsmBool[] boolVariables = new FsmBool[0];
		[SerializeField] private FsmString[] stringVariables = new FsmString[0];
		[SerializeField] private FsmVector2[] vector2Variables = new FsmVector2[0];
		[SerializeField] private FsmVector3[] vector3Variables = new FsmVector3[0];
		[SerializeField] private FsmColor[] colorVariables = new FsmColor[0];
		[SerializeField] private FsmRect[] rectVariables = new FsmRect[0];
		[SerializeField] private FsmQuaternion[] quaternionVariables = new FsmQuaternion[0];
		[SerializeField] private FsmGameObject[] gameObjectVariables = new FsmGameObject[0];
		[SerializeField] private FsmObject[] objectVariables = new FsmObject[0];
		[SerializeField] private FsmMaterial[] materialVariables = new FsmMaterial[0];
		[SerializeField] private FsmTexture[] textureVariables = new FsmTexture[0];
		[SerializeField] private FsmArray[] arrayVariables = new FsmArray[0];

		private IEnumerable<NamedVariable[]> Groups()
		{
			yield return floatVariables; yield return intVariables; yield return boolVariables; yield return stringVariables;
			yield return vector2Variables; yield return vector3Variables; yield return colorVariables; yield return rectVariables;
			yield return quaternionVariables; yield return gameObjectVariables; yield return objectVariables;
			yield return materialVariables; yield return textureVariables; yield return arrayVariables;
		}

		/// <summary>The variable of that name that is a <paramref name="kind"/>, or null.</summary>
		public NamedVariable Find(string name, Type kind)
		{
			foreach (NamedVariable[] group in Groups())
			{
				if (group == null) continue;
				foreach (NamedVariable v in group)
					if (v.Name == name && kind.IsInstanceOfType(v)) return v;
			}
			return null;
		}

		private T Find<T>(string name) where T : NamedVariable { return (T)Find(name, typeof(T)); }
		// like PlayMaker, a missing variable gives a detached one, so that callers can write to it
		private T Get<T>(string name) where T : NamedVariable, new() { return Find<T>(name) ?? new T { Name = name }; }

		public FsmFloat FindFsmFloat(string name) { return Find<FsmFloat>(name); }
		public FsmInt FindFsmInt(string name) { return Find<FsmInt>(name); }
		public FsmBool FindFsmBool(string name) { return Find<FsmBool>(name); }
		public FsmString FindFsmString(string name) { return Find<FsmString>(name); }
		public FsmGameObject FindFsmGameObject(string name) { return Find<FsmGameObject>(name); }
		public FsmFloat GetFsmFloat(string name) { return Get<FsmFloat>(name); }
		public FsmInt GetFsmInt(string name) { return Get<FsmInt>(name); }
		public FsmBool GetFsmBool(string name) { return Get<FsmBool>(name); }
		public FsmString GetFsmString(string name) { return Get<FsmString>(name); }
		public FsmColor GetFsmColor(string name) { return Get<FsmColor>(name); }
		public FsmGameObject GetFsmGameObject(string name) { return Get<FsmGameObject>(name); }
	}
}
