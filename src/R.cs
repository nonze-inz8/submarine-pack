using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public static class R
{
	private static readonly Dictionary<string, FieldInfo> cache = new Dictionary<string, FieldInfo>();

	public static FieldInfo F(Type t, string name)
	{
		string key = t.FullName + "::" + name;
		if (cache.TryGetValue(key, out var value))
		{
			return value;
		}
		value = AccessTools.Field(t, name);
		cache[key] = value;
		return value;
	}

	public static T Get<T>(object o, string name)
	{
		FieldInfo fieldInfo = F(o.GetType(), name);
		if (fieldInfo == null)
		{
			Plugin.Warn("no field " + o.GetType().Name + "." + name);
			return default;
		}
		return (T)fieldInfo.GetValue(o);
	}

	public static bool Set(object o, string name, object v)
	{
		FieldInfo fieldInfo = F(o.GetType(), name);
		if (fieldInfo == null)
		{
			Plugin.Warn("no field " + o.GetType().Name + "." + name);
			return false;
		}
		try
		{
			fieldInfo.SetValue(o, v);
			return true;
		}
		catch (Exception ex)
		{
			Plugin.Warn("set " + name + ": " + ex.Message);
			return false;
		}
	}

	public static float Mul(object o, string name, float m)
	{
		FieldInfo fieldInfo = F(o.GetType(), name);
		if (fieldInfo == null || fieldInfo.FieldType != typeof(float))
		{
			return 0f;
		}
		float num = (float)fieldInfo.GetValue(o) * m;
		fieldInfo.SetValue(o, num);
		return num;
	}

	public static void CopyData<T>(T src, T dst, params string[] skip) where T : Component
	{
		HashSet<string> hashSet = new HashSet<string>(skip);
		Type type = typeof(T);
		while (type != null && type != typeof(MonoBehaviour))
		{
			FieldInfo[] fields = type.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				if (hashSet.Contains(fieldInfo.Name))
				{
					continue;
				}
				Type fieldType = fieldInfo.FieldType;
				if (!typeof(Component).IsAssignableFrom(fieldType) && (!fieldType.IsArray || !typeof(Component).IsAssignableFrom(fieldType.GetElementType())) && !typeof(Delegate).IsAssignableFrom(fieldType))
				{
					try
					{
						fieldInfo.SetValue(dst, fieldInfo.GetValue(src));
					}
					catch
					{
					}
				}
			}
			type = type.BaseType;
		}
	}
}
