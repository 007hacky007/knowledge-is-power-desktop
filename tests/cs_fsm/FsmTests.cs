// Fills the runtime's objects from the serialized data the way Unity would, decodes every parameter with the runtime's
// own decoder and prints the result for tests/test_fsm.py; then runs a small machine to check transitions.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

public class Probe : FsmStateAction
{
	public static List<string> log = new List<string>();
	public FsmString label;
	public FsmEvent send;
	public bool stay;
	public override void OnEnter()
	{
		log.Add("enter " + label.Value);
		if (label.Value == "f") Fsm.DelayedEvent(null, FsmEvent.GetFsmEvent("TICK"), 0.25f); // a timer that repeats itself
		if (send != null) Fsm.Event(send);
		if (!stay) Finish();
	}
	public override void OnExit() { log.Add("exit " + label.Value); }
}

public static class FsmTests
{
	// serialized keys that only the editor cares about
	static readonly HashSet<string> Ignored = new HashSet<string>(("usedInTemplate events description docUrl showStateLabel " +
		"watermark password locked ExposedEvents EnableDebugFlow EnableBreakpoints activeStateName colorIndex position " +
		"isBreakpoint isSequence hideUnused customNames actionIsOpen actionHashCodes arrayParamTypes customTypeNames " +
		"functionCallParams fsmTemplateControlParams layoutOptionParams fsmEnumParams enumVariables categories " +
		"variableCategoryIDs tooltip showInInspector networkSync objectTypeName isSystemEvent isGlobal linkStyle " +
		"linkConstraint objectType arrayValue TargetTypeName BoolParameter.x EnumParameter ArrayParameter setProperty " +
		"serializedVersion m_PreInfinity m_PostInfinity m_RotationOrder").Split(' '));
	static readonly HashSet<string> unknown = new HashSet<string>();

	static object Fill(Type type, JsonElement node)
	{
		if (type == typeof(object)) return new object(); // curve keys: only their number is checked
		if (type == typeof(string)) return node.GetString();
		if (type.IsValueType && node.ValueKind == JsonValueKind.String)
		{
			string s = node.GetString();
			if (type == typeof(bool)) return s != "0";
			if (type.IsEnum) return Enum.ToObject(type, long.Parse(s));
			return Convert.ChangeType(s, type, CultureInfo.InvariantCulture);
		}
		if (type.IsArray || type.IsGenericType)
		{
			Type item = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
			var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(item));
			if (node.ValueKind == JsonValueKind.Array)
				foreach (JsonElement e in node.EnumerateArray()) list.Add(Fill(item, e));
			else if (node.GetString().Length > 0)
			{
				// Unity writes lists of numbers as one hex string, little endian
				byte[] b = Convert.FromHexString(node.GetString());
				int size = item == typeof(bool) || item == typeof(byte) ? 1 : 4;
				for (int i = 0; i < b.Length; i += size)
				{
					if (item == typeof(bool)) list.Add(b[i] != 0);
					else if (item == typeof(byte)) list.Add(b[i]);
					else if (item.IsEnum) list.Add(Enum.ToObject(item, BitConverter.ToInt32(b, i)));
					else list.Add(BitConverter.ToInt32(b, i));
				}
			}
			if (!type.IsArray) return list;
			Array array = Array.CreateInstance(item, list.Count);
			list.CopyTo(array, 0);
			return array;
		}
		if (node.ValueKind != JsonValueKind.Object) return null;
		JsonElement fileId;
		if (typeof(UnityEngine.Object).IsAssignableFrom(type) && node.TryGetProperty("fileID", out fileId))
		{
			if (fileId.GetString() == "0") return null;
			var reference = (UnityEngine.Object)Activator.CreateInstance(type);
			reference.id = fileId.GetString();
			return reference;
		}
		object o = Activator.CreateInstance(type);
		foreach (JsonProperty p in node.EnumerateObject())
		{
			FieldInfo field = null;
			for (Type t = type; t != null && field == null; t = t.BaseType)
				field = t.GetField(p.Name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			if (field != null) field.SetValue(o, Fill(field.FieldType, p.Value));
			else if (!Ignored.Contains(p.Name) && p.Value.ToString() != "[]" && p.Value.ToString() != "")
				unknown.Add(type.Name + "." + p.Name);
		}
		return o;
	}

	static T Get<T>(object o, string field)
	{
		return (T)o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);
	}

	static string Id(UnityEngine.Object o) { return o == null ? "0" : o.id; }

	/// <summary>A decoded value as plain data.</summary>
	static object Plain(object v)
	{
		if (v == null || v is string || v.GetType().IsPrimitive) return v;
		if (v is Vector2 v2) return new[] { v2.x, v2.y };
		if (v is Vector3 v3) return new[] { v3.x, v3.y, v3.z };
		if (v is Color c) return new[] { c.r, c.g, c.b, c.a };
		if (v is Rect r) return new[] { r.x, r.y, r.width, r.height };
		if (v is Quaternion q) return new[] { q.x, q.y, q.z, q.w };
		if (v is FsmEvent e) return e.Name;
		if (v is object[] list) return list.Select(Plain).ToArray();
		if (v is FsmArray a) return new object[] { a.Name, a.Length };
		if (v is NamedVariable n)
			return new object[] { n.Name, n.UseVariable, n.RawValue is UnityEngine.Object || n is FsmObject || n is FsmGameObject
				? Id((UnityEngine.Object)n.RawValue) : Plain(n.RawValue) };
		if (v is FsmOwnerDefault od) return new object[] { (int)od.OwnerOption, Plain(od.GameObject) };
		if (v is FsmEventTarget t)
			return new object[] { (int)t.target, Plain(t.excludeSelf), Plain(t.fsmName), Plain(t.sendToChildren), Plain(t.gameObject) };
		if (v is FsmAnimationCurve curve) return curve.curve.m_Curve.Length;
		if (v is FsmProperty p) return new object[] { p.PropertyName, Id(p.TargetObject.Value), Plain(p.ObjectParameter) };
		if (v is FsmVar var) return new object[] { var.variableName, (int)var.type, var.namedVar != null };
		if (v is UnityEngine.Object o) return Id(o);
		throw new Exception("no plain form of " + v.GetType());
	}

	static object DecodeAll(Fsm fsm)
	{
		var bind = typeof(Fsm).GetMethod("Bind", BindingFlags.Instance | BindingFlags.NonPublic);
		Func<NamedVariable, Type, NamedVariable> binder = (v, t) => (NamedVariable)bind.Invoke(fsm, new object[] { v, t });
		var states = new List<object>();
		foreach (FsmState state in Get<FsmState[]>(fsm, "states"))
		{
			ActionData data = Get<ActionData>(state, "actionData");
			var actions = new List<object>();
			for (int a = 0; a < data.ActionCount; a++)
			{
				var values = new List<object>();
				for (int i = data.FirstParam(a); i < data.EndParam(a);)
				{
					string name = data.ParamName(i);
					object value;
					i = data.Decode(i, Get<int>(fsm, "dataVersion"), null, binder, out value);
					values.Add(new object[] { name, Plain(value) });
				}
				actions.Add(new object[] { data.ActionName(a), data.ActionEnabled(a), values });
			}
			states.Add(new object[] { state.Name, actions });
		}
		return states;
	}

	static void Behaviour(JsonElement machine)
	{
		var go = new GameObject();
		var component = new PlayMakerFSM { gameObject = go };
		go.components.Add(component);
		var fsm = (Fsm)Fill(typeof(Fsm), machine);
		fsm.Load(component);
		fsm.Start();
		Check("finished chain and event on entry", "enter a,exit a,enter b,exit b,enter c");
		fsm.Event("nothing");
		fsm.Event("GLOBAL");
		Check("global transition", "exit c,enter d");
		fsm.Event("GO");
		Check("state transition", "exit d,enter c");
		fsm.DelayedEvent(null, FsmEvent.GetFsmEvent("GLOBAL"), 0.25f);
		fsm.Update();
		fsm.Update();
		Check("delayed event waits", "");
		fsm.Update();
		Check("delayed event fires", "exit c,enter d");
		fsm.DelayedEvent(null, FsmEvent.GetFsmEvent("GLOBAL"), 0.05f);
		fsm.Event("GO");
		fsm.Update();
		Check("delayed event dropped with its state", "exit d,enter c");
		fsm.Stop();
		fsm.Start();
		Check("restart", "exit c,enter a,exit a,enter b,exit b,enter c");
		fsm.Event("TIMER");
		Check("timer starts", "exit c,enter f");
		for (int period = 1; period <= 2; period++)
		{
			fsm.Update();
			fsm.Update();
			Check("timer waits, period " + period, "");
			fsm.Update();
			Check("timer fires, period " + period, "exit f,enter f");
		}
		component.enabled = false;
		fsm.Event("GLOBAL");
		Check("disabled machine ignores events", "");
		component.enabled = true;
		fsm.Event("LOOP");
		if (Debug.errors.Count != 1 || !Debug.errors[0].Contains("endless loop")) throw new Exception("loop: " + string.Join("; ", Debug.errors));
		Debug.errors.Clear();
	}

	static void Equal(string what, object expected, object got)
	{
		if (!expected.Equals(got)) throw new Exception(what + ": expected " + expected + ", got " + got);
	}

	static T Action<T>() where T : FsmStateAction, new() { return new T { Fsm = new Fsm() }; }
	static FsmFloat None() { return new FsmFloat { UseVariable = true }; }

	static FsmOwnerDefault On(GameObject go)
	{
		return new FsmOwnerDefault { OwnerOption = OwnerDefaultOption.SpecifyGameObject, GameObject = go };
	}

	static void ArrayWalk()
	{
		var walk = Action<ArrayGetNext>();
		walk.array = (FsmArray)Fill(typeof(FsmArray), JsonDocument.Parse("{\"type\": \"1\", \"intValues\": \"0700000009000000\"}").RootElement);
		walk.startIndex = 0;
		walk.endIndex = 0;
		walk.result = new FsmVar { namedVar = new FsmInt() };
		walk.currentIndex = 5;
		foreach (var step in new[] { (item: 7, index: 1), (item: 9, index: 2), (item: 9, index: 0), (item: 7, index: 1) })
		{
			walk.OnEnter();
			Equal("array item", step.item, walk.result.GetValue());
			Equal("array index", step.index, walk.currentIndex.Value);
		}
	}

	/// <summary>Position, rotation and translate wait for the first update unless one-shot; scale does not.</summary>
	static void Transforms()
	{
		foreach (bool every in new[] { false, true })
			foreach (bool late in new[] { false, true })
			{
				var go = new GameObject();
				var move = Action<Translate>();
				var place = Action<SetPosition>();
				var turn = Action<SetRotation>();
				var scale = Action<SetScale>();
				move.gameObject = place.gameObject = turn.gameObject = scale.gameObject = On(go);
				move.vector = new FsmVector3 { Value = new Vector3(1, 0, 0) };
				place.vector = new FsmVector3 { Value = new Vector3(0, 2, 0) };
				turn.vector = new FsmVector3 { Value = new Vector3(0, 3, 0) };
				turn.quaternion = new FsmQuaternion { UseVariable = true };
				scale.vector = new FsmVector3 { Value = new Vector3(4, 4, 4) };
				move.x = move.y = move.z = place.x = place.y = place.z = None();
				turn.xAngle = turn.yAngle = turn.zAngle = scale.x = scale.y = scale.z = None();
				foreach (LateFrameAction a in new LateFrameAction[] { move, place, turn, scale })
				{
					a.everyFrame = every;
					a.lateUpdate = late;
				}
				string form = " (every " + every + ", late " + late + ")";
				bool onEntry = !every && !late;
				scale.OnEnter();
				Equal("scale on entry" + form, 4f, go.transform.localScale.x);
				turn.OnEnter();
				Equal("rotation on entry" + form, onEntry ? 3f : 0f, go.transform.eulerAngles.y);
				move.OnEnter();
				Equal("translate on entry" + form, onEntry ? 1f : 0f, go.transform.position.x);
				place.OnEnter();
				Equal("position on entry" + form, onEntry ? 2f : 0f, go.transform.position.y);
				Equal("finished on entry" + form, onEntry, place.Finished);
				if (onEntry) continue;
				go.transform.position = new Vector3();
				if (late) { move.OnUpdate(); Equal("late translate in update" + form, 0f, go.transform.position.x); move.OnLateUpdate(); }
				else move.OnUpdate();
				Equal("translate on the first update" + form, 1f, go.transform.position.x);
			}
	}

	static void Curve()
	{
		foreach (float delay in new[] { 0f, 0.15f })
		{
			var animate = Action<AnimateFloatV2>();
			animate.floatVariable = 10;
			animate.animCurve = new FsmAnimationCurve
			{
				curve = new AnimationCurve { keys = new[] { new Keyframe { time = 0, value = 1 }, new Keyframe { time = 0.2f, value = 3 } } }
			};
			animate.calculation = AnimateFloatV2.Calculation.SetValue;
			animate.time = None();
			animate.speed = None();
			animate.delay = delay;
			animate.ignoreCurveOffset = false;
			animate.OnEnter();
			Equal("curve writes nothing on entry", 10f, animate.floatVariable.Value);
			for (int i = 0; i < (delay > 0 ? 2 : 1); i++)
			{
				animate.OnUpdate();
				Equal("curve writes nothing while the delay runs out, delay " + delay, 10f, animate.floatVariable.Value);
			}
			animate.OnUpdate();
			Equal("curve first value, delay " + delay, 2f, animate.floatVariable.Value);
			animate.OnUpdate();
			Equal("curve end, delay " + delay, 3f, animate.floatVariable.Value);
			Equal("curve not finished with its last value", false, animate.Finished);
			animate.OnUpdate();
			Equal("curve finished an update later", true, animate.Finished);
		}
	}

	static void Check(string what, string expected)
	{
		string got = string.Join(",", Probe.log);
		Probe.log.Clear();
		if (got != expected) throw new Exception(what + ": expected '" + expected + "', got '" + got + "' " + string.Join("; ", Debug.errors));
	}

	public static void Main(string[] args)
	{
		JsonElement root = JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
		Resources.globals = Fill(typeof(PlayMakerGlobals), root.GetProperty("globals"));
		var results = root.GetProperty("machines").EnumerateArray().Select(m => DecodeAll((Fsm)Fill(typeof(Fsm), m))).ToList();
		var errors = Debug.errors.ToList();
		Debug.errors.Clear();
		Behaviour(root.GetProperty("behaviour"));
		ArrayWalk();
		Transforms();
		Curve();
		Console.WriteLine(JsonSerializer.Serialize(new { results, errors, unknown }));
	}
}
