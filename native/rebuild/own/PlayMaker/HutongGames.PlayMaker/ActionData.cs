// The port's own code: reads the serialized action parameters of a PlayMaker state.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	/// <summary>How a parameter is stored (PlayMaker's numbering).</summary>
	public enum ParamDataType
	{
		Integer, Boolean, Float, String, Color, ObjectReference, LayerMask, Enum, Vector2, Vector3, Vector4, Rect, Array,
		Character, AnimationCurve, FsmFloat, FsmInt, FsmBool, FsmString, FsmGameObject, FsmOwnerDefault, FunctionCall,
		FsmAnimationCurve, FsmEvent, FsmObject, FsmColor, Unsupported, GameObject, FsmVector3, LayoutOption, FsmRect,
		FsmEventTarget, FsmMaterial, FsmTexture, Quaternion, FsmQuaternion, FsmProperty, FsmVector2, FsmTemplateControl,
		FsmVar, CustomClass, FsmArray, FsmEnum
	}

	/// <summary>
	/// The actions of one state as parallel lists: per parameter a name, a type and a position, which is either an index
	/// into the list for that type or an offset into byteData.
	/// </summary>
	[Serializable]
	public class ActionData
	{
		[SerializeField] private List<string> actionNames;
		[SerializeField] private List<bool> actionEnabled;
		[SerializeField] private List<int> actionStartIndex;
		[SerializeField] private List<UnityEngine.Object> unityObjectParams;
		[SerializeField] private List<FsmGameObject> fsmGameObjectParams;
		[SerializeField] private List<FsmOwnerDefault> fsmOwnerDefaultParams;
		[SerializeField] private List<FsmAnimationCurve> animationCurveParams;
		[SerializeField] private List<FsmEventTarget> fsmEventTargetParams;
		[SerializeField] private List<FsmProperty> fsmPropertyParams;
		[SerializeField] private List<FsmString> fsmStringParams;
		[SerializeField] private List<FsmObject> fsmObjectParams;
		[SerializeField] private List<FsmVar> fsmVarParams;
		[SerializeField] private List<FsmArray> fsmArrayParams;
		[SerializeField] private List<FsmFloat> fsmFloatParams;
		[SerializeField] private List<FsmInt> fsmIntParams;
		[SerializeField] private List<FsmBool> fsmBoolParams;
		[SerializeField] private List<FsmVector2> fsmVector2Params;
		[SerializeField] private List<FsmVector3> fsmVector3Params;
		[SerializeField] private List<FsmColor> fsmColorParams;
		[SerializeField] private List<FsmRect> fsmRectParams;
		[SerializeField] private List<FsmQuaternion> fsmQuaternionParams;
		[SerializeField] private List<string> stringParams;
		[SerializeField] private List<byte> byteData;
		[SerializeField] private List<int> arrayParamSizes;
		[SerializeField] private List<int> customTypeSizes;
		[SerializeField] private List<ParamDataType> paramDataType;
		[SerializeField] private List<string> paramName;
		[SerializeField] private List<int> paramDataPos;
		[SerializeField] private List<int> paramByteDataSize;

		[NonSerialized] private byte[] bytes;

		// plain values kept in byteData
		private static readonly Dictionary<ParamDataType, Func<byte[], int, object>> Plain =
			new Dictionary<ParamDataType, Func<byte[], int, object>>
			{
				{ ParamDataType.Integer, (b, p) => BitConverter.ToInt32(b, p) },
				{ ParamDataType.Enum, (b, p) => BitConverter.ToInt32(b, p) },
				{ ParamDataType.LayerMask, (b, p) => BitConverter.ToInt32(b, p) },
				{ ParamDataType.Boolean, (b, p) => BitConverter.ToBoolean(b, p) },
				{ ParamDataType.Float, (b, p) => F(b, p, 0) },
				{ ParamDataType.Vector2, (b, p) => new Vector2(F(b, p, 0), F(b, p, 1)) },
				{ ParamDataType.Vector3, (b, p) => new Vector3(F(b, p, 0), F(b, p, 1), F(b, p, 2)) },
				{ ParamDataType.Color, (b, p) => new Color(F(b, p, 0), F(b, p, 1), F(b, p, 2), F(b, p, 3)) },
				{ ParamDataType.Quaternion, (b, p) => new Quaternion(F(b, p, 0), F(b, p, 1), F(b, p, 2), F(b, p, 3)) },
			};

		// variables kept in byteData by the old data format: the value, then "use variable" and the variable's name
		private static readonly Dictionary<ParamDataType, Packed> Variables = new Dictionary<ParamDataType, Packed>
		{
			{ ParamDataType.FsmFloat, new Packed(4, (b, p) => new FsmFloat { Value = F(b, p, 0) }) },
			{ ParamDataType.FsmInt, new Packed(4, (b, p) => new FsmInt { Value = BitConverter.ToInt32(b, p) }) },
			{ ParamDataType.FsmBool, new Packed(1, (b, p) => new FsmBool { Value = BitConverter.ToBoolean(b, p) }) },
			{ ParamDataType.FsmVector2, new Packed(8, (b, p) => new FsmVector2 { Value = new Vector2(F(b, p, 0), F(b, p, 1)) }) },
			{ ParamDataType.FsmVector3, new Packed(12, (b, p) => new FsmVector3 { Value = new Vector3(F(b, p, 0), F(b, p, 1), F(b, p, 2)) }) },
			{ ParamDataType.FsmColor, new Packed(16, (b, p) => new FsmColor { Value = new Color(F(b, p, 0), F(b, p, 1), F(b, p, 2), F(b, p, 3)) }) },
			{ ParamDataType.FsmRect, new Packed(16, (b, p) => new FsmRect { Value = new Rect(F(b, p, 0), F(b, p, 1), F(b, p, 2), F(b, p, 3)) }) },
			{ ParamDataType.FsmQuaternion, new Packed(16, (b, p) => new FsmQuaternion { Value = new Quaternion(F(b, p, 0), F(b, p, 1), F(b, p, 2), F(b, p, 3)) }) },
		};

		// indexed by VariableType
		private static readonly Type[] VariableClasses =
		{
			typeof(FsmFloat), typeof(FsmInt), typeof(FsmBool), typeof(FsmGameObject), typeof(FsmString), typeof(FsmVector2),
			typeof(FsmVector3), typeof(FsmColor), typeof(FsmRect), typeof(FsmMaterial), typeof(FsmTexture),
			typeof(FsmQuaternion), typeof(FsmObject), typeof(FsmArray)
		};

		private sealed class Packed
		{
			public readonly int Size;
			public readonly Func<byte[], int, NamedVariable> Read;
			public Packed(int size, Func<byte[], int, NamedVariable> read) { Size = size; Read = read; }
		}

		private static float F(byte[] b, int pos, int i) { return BitConverter.ToSingle(b, pos + 4 * i); }

		public int ActionCount { get { return actionNames == null ? 0 : actionNames.Count; } }
		public string ActionName(int action) { return actionNames[action]; }
		public bool ActionEnabled(int action) { return actionEnabled[action]; }
		public int FirstParam(int action) { return actionStartIndex[action]; }
		public int EndParam(int action) { return action + 1 < ActionCount ? actionStartIndex[action + 1] : paramName.Count; }
		public string ParamName(int i) { return paramName[i]; }

		/// <summary>
		/// Decodes parameter i into <paramref name="value"/> and returns the index of the next one (arrays and custom
		/// classes are followed by their elements and fields). <paramref name="target"/> is the type of the field the value
		/// is for; without it, arrays and custom classes come out as object[]. <paramref name="bind"/> swaps a variable
		/// reference for the variable itself.
		/// </summary>
		public int Decode(int i, int version, Type target, Func<NamedVariable, Type, NamedVariable> bind, out object value)
		{
			ParamDataType kind = paramDataType[i];
			int pos = paramDataPos[i], size = paramByteDataSize[i];
			if (bytes == null) bytes = byteData == null ? new byte[0] : byteData.ToArray();
			if (kind == ParamDataType.Array)
			{
				Type element = target == null ? null : target.GetElementType();
				Array array = Array.CreateInstance(element ?? typeof(object), arrayParamSizes[pos]);
				i++;
				for (int k = 0; k < array.Length; k++)
				{
					object item;
					i = Decode(i, version, element, bind, out item);
					array.SetValue(element == null ? item : Fit(item, element), k);
				}
				value = array;
				return i;
			}
			if (kind == ParamDataType.CustomClass)
			{
				object custom = target == null ? null : Activator.CreateInstance(target);
				object[] raw = new object[customTypeSizes[pos]];
				i++;
				for (int k = 0; k < raw.Length; k++)
				{
					FieldInfo field = target == null ? null : target.GetField(paramName[i]);
					if (target != null && field == null) throw new NotSupportedException("no field " + paramName[i] + " in " + target.Name);
					i = Decode(i, version, field == null ? null : field.FieldType, bind, out raw[k]);
					if (field != null) field.SetValue(custom, Fit(raw[k], field.FieldType));
				}
				value = custom ?? raw;
				return i;
			}

			Func<byte[], int, object> plain;
			Packed packed;
			if (size > 0 && Plain.TryGetValue(kind, out plain)) value = plain(bytes, pos);
			else if (size > 0 && Variables.TryGetValue(kind, out packed))
			{
				NamedVariable v = packed.Read(bytes, pos);
				v.UseVariable = size > packed.Size && bytes[pos + packed.Size] != 0;
				if (size > packed.Size + 1) v.Name = Encoding.UTF8.GetString(bytes, pos + packed.Size + 1, size - packed.Size - 1);
				value = Bind(v, v.GetType(), bind);
			}
			else if (kind == ParamDataType.String || kind == ParamDataType.FsmEvent)
			{
				string s = size > 0 ? Encoding.UTF8.GetString(bytes, pos, size) : version > 1 ? stringParams[pos] : "";
				value = kind == ParamDataType.String ? (object)s : FsmEvent.GetFsmEvent(s);
			}
			else value = Listed(kind, pos, bind);
			return i + 1;
		}

		private static NamedVariable Bind(NamedVariable v, Type type, Func<NamedVariable, Type, NamedVariable> bind)
		{
			return v != null && bind != null && v.UsesVariable ? bind(v, type) : v;
		}

		private object Listed(ParamDataType kind, int pos, Func<NamedVariable, Type, NamedVariable> bind)
		{
			Func<NamedVariable, NamedVariable> b = v => v == null ? null : Bind(v, v.GetType(), bind);
			switch (kind)
			{
				case ParamDataType.ObjectReference:
				case ParamDataType.GameObject: return unityObjectParams[pos];
				case ParamDataType.FsmAnimationCurve: return animationCurveParams[pos];
				case ParamDataType.FsmFloat: return b(fsmFloatParams[pos]);
				case ParamDataType.FsmInt: return b(fsmIntParams[pos]);
				case ParamDataType.FsmBool: return b(fsmBoolParams[pos]);
				case ParamDataType.FsmString: return b(fsmStringParams[pos]);
				case ParamDataType.FsmVector2: return b(fsmVector2Params[pos]);
				case ParamDataType.FsmVector3: return b(fsmVector3Params[pos]);
				case ParamDataType.FsmColor: return b(fsmColorParams[pos]);
				case ParamDataType.FsmRect: return b(fsmRectParams[pos]);
				case ParamDataType.FsmQuaternion: return b(fsmQuaternionParams[pos]);
				case ParamDataType.FsmGameObject: return b(fsmGameObjectParams[pos]);
				case ParamDataType.FsmObject: return b(fsmObjectParams[pos]);
				case ParamDataType.FsmArray: return b(fsmArrayParams[pos]);
				case ParamDataType.FsmMaterial:
				{
					// stored as a plain FsmObject; a variable reference binds to the material variable
					FsmObject o = fsmObjectParams[pos];
					FsmMaterial m = new FsmMaterial { Name = o.Name, UseVariable = o.UseVariable };
					((FsmObject)m).Value = o.Value;
					return Bind(m, typeof(FsmMaterial), bind);
				}
				case ParamDataType.FsmOwnerDefault:
				{
					FsmOwnerDefault o = fsmOwnerDefaultParams[pos];
					o.GameObject = (FsmGameObject)b(o.GameObject);
					return o;
				}
				case ParamDataType.FsmEventTarget:
				{
					FsmEventTarget t = fsmEventTargetParams[pos];
					t.excludeSelf = (FsmBool)b(t.excludeSelf);
					t.fsmName = (FsmString)b(t.fsmName);
					t.sendToChildren = (FsmBool)b(t.sendToChildren);
					if (t.gameObject != null) t.gameObject.GameObject = (FsmGameObject)b(t.gameObject.GameObject);
					return t;
				}
				case ParamDataType.FsmProperty:
				{
					FsmProperty p = fsmPropertyParams[pos];
					foreach (FieldInfo field in typeof(FsmProperty).GetFields())
						if (typeof(NamedVariable).IsAssignableFrom(field.FieldType))
							field.SetValue(p, b((NamedVariable)field.GetValue(p)));
					return p;
				}
				case ParamDataType.FsmVar:
				{
					FsmVar v = fsmVarParams[pos];
					if (v.useVariable && bind != null && !string.IsNullOrEmpty(v.variableName))
					{
						Type wanted = v.type < 0 || (int)v.type >= VariableClasses.Length ? typeof(NamedVariable) : VariableClasses[(int)v.type];
						NamedVariable found = bind(new NamedVariable { Name = v.variableName, UseVariable = true }, wanted);
						v.namedVar = found.GetType() == typeof(NamedVariable) ? null : found;
					}
					return v;
				}
				default: throw new NotSupportedException("parameter type " + kind);
			}
		}

		/// <summary>A value as the field type wants it: enums from their number, a missing object reference as null.</summary>
		public static object Fit(object value, Type type)
		{
			if (value == null) return null;
			if (type.IsEnum) return System.Enum.ToObject(type, value);
			if (type.IsInstanceOfType(value)) return value;
			if (value is UnityEngine.Object) return null;
			return Convert.ChangeType(value, type);
		}
	}
}
