using UnityEditor;
using UnityEngine;

namespace SimpleTimelines {
[CustomEditor(typeof(ParameterFader<>), true)]
public class ParameterFaderEditor : Editor
{
    private const float  ColumnSpacing = 4f;
    private const string ScriptName    = "m_Script";
    private const string FromName      = "<" + nameof(ParameterFader<object>.From) + ">k__BackingField";
    private const string ToName        = "<" + nameof(ParameterFader<object>.To)   + ">k__BackingField";

    private static GUIStyle _headerStyle;

    private SerializedProperty _from;
    private SerializedProperty _to;

    private static GUIStyle HeaderStyle => _headerStyle ??= new GUIStyle(EditorStyles.miniBoldLabel)
    {
        alignment = TextAnchor.MiddleCenter
    };

    private void OnEnable()
    {
        _from = serializedObject.FindProperty(FromName);
        _to   = serializedObject.FindProperty(ToName);
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawOtherProperties();

        if (_from != null && _to != null)
        {
            EditorGUILayout.Space();
            DrawHeader();
            DrawChildren(_from, _to);
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawOtherProperties()
    {
        var property = serializedObject.GetIterator();

        for (var hasNext = property.NextVisible(true); hasNext; hasNext = property.NextVisible(false))
        {
            if (property.name is FromName or ToName)
            {
                continue;
            }

            using (new EditorGUI.DisabledScope(property.name == ScriptName))
            {
                EditorGUILayout.PropertyField(property, true);
            }
        }
    }

    private new void DrawHeader()
    {
        var rect = EditorGUILayout.GetControlRect();
            rect = EditorGUI.PrefixLabel(rect, GUIContent.none);

        SplitColumns(rect, out var fromRect, out var toRect);

        DrawHeaderLabel(fromRect, "From", _from);
        DrawHeaderLabel(toRect,   "To",   _to);
    }

    private static void DrawHeaderLabel(Rect rect, string text, SerializedProperty property)
    {
        // NOTE:
        // BeginProperty/EndProperty gives the label the property context menu (Copy / Paste).

        var label = EditorGUI.BeginProperty(rect, new GUIContent(text), property);

        GUI.Label(rect, label, HeaderStyle);

        EditorGUI.EndProperty();
    }

    private static void DrawChildren(SerializedProperty fromParent, SerializedProperty toParent)
    {
        var from = fromParent.Copy();
        var end  = fromParent.GetEndProperty();

        for (var hasNext = from.NextVisible(true); hasNext && !SerializedProperty.EqualContents(from, end); hasNext = from.NextVisible(false))
        {
            var to = toParent.FindPropertyRelative(from.name);

            if (to == null)
            {
                continue;
            }

            if (IsNested(from))
            {
                from.isExpanded = EditorGUILayout.Foldout(from.isExpanded, from.displayName, true);

                if (from.isExpanded)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        DrawChildren(from, to);
                    }
                }

                continue;
            }

            DrawRow(from, to);
        }
    }

    private static void DrawRow(SerializedProperty from, SerializedProperty to)
    {
        var height = Mathf.Max(EditorGUI.GetPropertyHeight(from, GUIContent.none, true),
                               EditorGUI.GetPropertyHeight(to,   GUIContent.none, true));
        var rect   = EditorGUILayout.GetControlRect(true, height);
        var label  = new GUIContent(from.displayName, from.tooltip);

        rect = EditorGUI.PrefixLabel(rect, label);

        SplitColumns(rect, out var fromRect, out var toRect);

        // NOTE:
        // PrefixLabel already applied the indent. Avoid indenting the fields again.
        using (new EditorGUI.IndentLevelScope(-EditorGUI.indentLevel))
        {
            EditorGUI.PropertyField(fromRect, from, GUIContent.none, true);
            EditorGUI.PropertyField(toRect,   to,   GUIContent.none, true);
        }
    }

    private static void SplitColumns(Rect rect, out Rect fromRect, out Rect toRect)
    {
        var width = (rect.width - ColumnSpacing) * 0.5f;

        fromRect = new Rect(rect.x,                        rect.y, width, rect.height);
        toRect   = new Rect(fromRect.xMax + ColumnSpacing, rect.y, width, rect.height);
    }

    private static bool IsNested(SerializedProperty property)
    {
        return property.propertyType == SerializedPropertyType.Generic
            && !property.isArray
            && property.hasVisibleChildren;
    }
}}