// The port's own code: PlayMaker action that sets a field or property of a Unity object by name.
using System.Reflection;
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetProperty : FrameAction
	{
		public FsmProperty targetProperty;

		protected override void Apply()
		{
			Object target = targetProperty.TargetObject.Value;
			if (target == null) return;
			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			FieldInfo field = target.GetType().GetField(targetProperty.PropertyName, flags);
			PropertyInfo property = field != null ? null : target.GetType().GetProperty(targetProperty.PropertyName, flags);
			if (field != null) field.SetValue(target, ValueFor(field.FieldType));
			else if (property != null && property.CanWrite) property.SetValue(target, ValueFor(property.PropertyType), null);
			else LogError("no property " + targetProperty.PropertyName);
		}

		/// <summary>The parameter that goes with the member's type.</summary>
		private object ValueFor(System.Type type)
		{
			FsmProperty p = targetProperty;
			if (type == typeof(bool)) return p.BoolParameter.Value;
			if (type == typeof(float)) return p.FloatParameter.Value;
			if (type == typeof(int)) return p.IntParameter.Value;
			if (type == typeof(string)) return p.StringParameter.Value;
			if (type == typeof(GameObject)) return p.GameObjectParameter.Value;
			if (type == typeof(Vector2)) return p.Vector2Parameter.Value;
			if (type == typeof(Vector3)) return p.Vector3Parameter.Value;
			if (type == typeof(Rect)) return p.RectParamater.Value;
			if (type == typeof(Quaternion)) return p.QuaternionParameter.Value;
			if (type == typeof(Color)) return p.ColorParameter.Value;
			if (type == typeof(Material)) return p.MaterialParameter.RawValue;
			if (type == typeof(Texture)) return p.TextureParameter.RawValue;
			return p.ObjectParameter.Value;
		}
	}
}
