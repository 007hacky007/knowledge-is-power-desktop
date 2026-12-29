// Port's own stand-in for the few tween calls of the menu and notification code (move with ease-in-out-back).
using System;
using System.Collections;
using UnityEngine;

public class iTween : MonoBehaviour
{
	public enum EaseType
	{
		easeInOutBack = 28
	}

	Vector3 m_from, m_to;
	float m_time, m_elapsed;
	bool m_local, m_started;

	public static Hashtable Hash(params object[] args)
	{
		var table = new Hashtable();
		for (int i = 0; i + 1 < args.Length; i += 2) table[args[i]] = args[i + 1];
		return table;
	}

	// Arguments: position, islocal, time. A new move replaces a running one.
	public static void MoveTo(GameObject target, Hashtable args)
	{
		Stop(target);
		var tween = target.AddComponent<iTween>();
		tween.m_to = (Vector3)args["position"];
		tween.m_local = args.ContainsKey("islocal") && (bool)args["islocal"];
		tween.m_time = Convert.ToSingle(args["time"]);
	}

	public static void Stop(GameObject target)
	{
		foreach (iTween tween in target.GetComponents<iTween>())
		{
			tween.enabled = false;
			Destroy(tween);
		}
	}

	public static int Count(GameObject target)
	{
		return target.GetComponents<iTween>().Length;
	}

	void Update()
	{
		if (!m_started)
		{
			m_started = true;
			m_from = m_local ? transform.localPosition : transform.position;
		}
		m_elapsed += Time.deltaTime;
		float t = m_time > 0f ? Mathf.Clamp01(m_elapsed / m_time) : 1f;
		Vector3 p = Vector3.LerpUnclamped(m_from, m_to, InOutBack(t));
		if (m_local) transform.localPosition = p;
		else transform.position = p;
		if (t >= 1f)
		{
			enabled = false;
			Destroy(this);
		}
	}

	static float InOutBack(float t)
	{
		const float s = 1.70158f * 1.525f;
		t *= 2f;
		if (t < 1f) return 0.5f * t * t * ((s + 1f) * t - s);
		t -= 2f;
		return 0.5f * (t * t * ((s + 1f) * t + s) + 2f);
	}
}
