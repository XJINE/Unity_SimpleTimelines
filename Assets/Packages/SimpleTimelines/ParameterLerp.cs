using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SimpleTimelines {
public static class ParameterLerp
{
    private const BindingFlags Flags = BindingFlags.Instance 
                                     | BindingFlags.Public
                                     | BindingFlags.NonPublic;

    private static readonly Dictionary<Type, FieldInfo[]> FieldsCache = new();

    public static void Lerp(object from, object to, object result, float t)
    {
        foreach (var field in GetFields(result.GetType()))
        {
            var fromValue = field.GetValue(from);
            var toValue   = field.GetValue(to);

            if (TryLerpValue(field.FieldType, fromValue, toValue, t, out var value))
            {
                field.SetValue(result, value);
                continue;
            }

            if (IsNestedParameter(field.FieldType))
            {
                var resultValue = field.GetValue(result);

                if (fromValue != null && toValue != null && resultValue != null)
                {
                    Lerp(fromValue, toValue, resultValue, t);
                }
            }
        }
    }

    private static bool TryLerpValue(Type type, object from, object to, float t, out object value)
    {
        if      (type == typeof(float  )) value = Mathf  .LerpUnclamped((float)from, (float)to, t);
        else if (type == typeof(double )) value = (double)from + ((double)to - (double)from) * t;
        else if (type == typeof(int    )) value = Mathf  .RoundToInt(Mathf.LerpUnclamped((int)from, (int)to, t));
        else if (type == typeof(Vector2)) value = Vector2.LerpUnclamped((Vector2)from, (Vector2)to, t);
        else if (type == typeof(Vector3)) value = Vector3.LerpUnclamped((Vector3)from, (Vector3)to, t);
        else if (type == typeof(Vector4)) value = Vector4.LerpUnclamped((Vector4)from, (Vector4)to, t);
        else if (type == typeof(Color  )) value = Color  .LerpUnclamped((Color  )from, (Color  )to, t);
        else if (type.IsValueType || type == typeof(string)) value = t < 0.5f ? from : to;
        else
        {
            value = null;
            return false;
        }

        return true;
    }

    private static bool IsNestedParameter(Type type)
    {
        return type.IsClass
            && type.IsSerializable
            && !typeof(IEnumerable)       .IsAssignableFrom(type)
            && !typeof(UnityEngine.Object).IsAssignableFrom(type);
    }

    private static FieldInfo[] GetFields(Type type)
    {
        if (FieldsCache.TryGetValue(type, out var fields))
        {
            return fields;
        }

        fields = type.GetFields(Flags)
                     .Where(field => !field.IsInitOnly
                                  && !field.IsNotSerialized
                                  && (field.IsPublic || field.IsDefined(typeof(SerializeField))))
                     .ToArray();

        FieldsCache[type] = fields;

        return fields;
    }
}}