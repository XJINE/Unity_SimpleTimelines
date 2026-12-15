using System;
using UnityEditor;
using UnityEngine;

namespace SimpleTimelines {
[CustomEditor(typeof(Timeline))]
public class TimelineEditor : Editor
{
    private enum Kind     { None, Track, TimeEvent }
    private enum DragMode { None, Move, ResizeStart, ResizeEnd }

    private readonly struct View
    {
        public readonly Rect  Area;
        public readonly Rect  Content;
        public readonly float EndSec;
        public readonly float PixelsPerSec;
        public readonly int   ControlId;

        public View(Rect area, float endSec, int controlId)
        {
            Area         = area;
            Content      = new Rect(area.x + Padding, area.y, area.width - Padding * 2f, area.height);
            EndSec       = endSec;
            PixelsPerSec = Content.width / endSec;
            ControlId    = controlId;
        }

        public float ToX(float sec)
        {
            return Mathf.Round(Content.x + sec * PixelsPerSec);
        }
    }

    private const float  RulerHeight        = 20f;
    private const float  RowHeight          = 20f;
    private const float  Padding            = 8f;
    private const float  BarMargin          = 3f;
    private const float  MinBarWidth        = 2f;
    private const float  MinHitWidth        = 12f;
    private const float  EdgeWidth          = 6f;
    private const float  MarkerSize         = 8f;
    private const float  MinorTickHeight    = 5f;
    private const float  LabelOffset        = 4f;
    private const float  DragThreshold      = 3f;
    private const float  MinViewSec         = 0.01f;
    private const float  MinMajorTickPixels = 60f;
    private const int    MinorDivision      = 10;
    private const int    MaxTickCount       = 2000;
    private const int    MinStepExponent    = -2;
    private const int    MaxStepExponent    = 38;
    private const double RoundStepSec       = 0.01d;
    private const string PersistentCalls    = "m_PersistentCalls.m_Calls";

    private static readonly double[] StepFactors = { 1d, 2d, 5d };

    private static readonly Color BackColor        = new (0.16f, 0.16f, 0.16f);
    private static readonly Color RulerColor       = new (0.22f, 0.22f, 0.22f);
    private static readonly Color OutsideColor     = new (0.00f, 0.00f, 0.00f, 0.35f);
    private static readonly Color TickColor        = new (1.00f, 1.00f, 1.00f, 0.35f);
    private static readonly Color GridColor        = new (1.00f, 1.00f, 1.00f, 0.06f);
    private static readonly Color SelectedRowColor = new (1.00f, 1.00f, 1.00f, 0.08f);
    private static readonly Color SelectedColor    = new (1.00f, 1.00f, 1.00f);
    private static readonly Color TrackColor       = new (0.27f, 0.52f, 0.83f);
    private static readonly Color TimeEventColor   = new (0.93f, 0.66f, 0.22f);
    private static readonly Color PlayheadColor    = new (0.95f, 0.30f, 0.30f);
    private static readonly Color LabelColor       = new (0.90f, 0.90f, 0.90f);

    private static GUIStyle _labelStyle;

    private SerializedProperty _script;
    private SerializedProperty _duration;
    private SerializedProperty _tracks;
    private SerializedProperty _events;

    private Kind     _selectedKind;
    private int      _selectedIndex;
    private DragMode _dragMode;
    private float    _dragMouseX;
    private float    _dragStartSec;
    private float    _dragEndSec;
    private float    _dragViewEndSec;
    private bool     _isDragMoved;

    private static GUIStyle LabelStyle => _labelStyle ??= new GUIStyle(EditorStyles.miniLabel)
    {
        alignment = TextAnchor.MiddleLeft,
        normal    = { textColor = LabelColor }
    };

    private void OnEnable()
    {
        _script   = serializedObject.FindProperty("m_Script");
        _duration = serializedObject.FindProperty(BackingField(nameof(Timeline.Duration)));
        _tracks   = serializedObject.FindProperty(BackingField(nameof(Timeline.Tracks  )));
        _events   = serializedObject.FindProperty(BackingField(nameof(Timeline.Events  )));
    }

    private static string BackingField(string propertyName)
    {
        return $"<{propertyName}>k__BackingField";
    }

    public override bool RequiresConstantRepaint()
    {
        return Application.isPlaying;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // NOTE:
        // The arrays can shrink by undo or by the lists below.
        // Fix the selection only in Layout, so the controls stay the same within a frame.
        if (Event.current.type == EventType.Layout)
        {
            var selectedArray = GetSelectedArray();

            if (selectedArray != null && selectedArray.arraySize <= _selectedIndex)
            {
                _selectedKind = Kind.None;
            }
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(_script);
        }

        EditorGUILayout.PropertyField(_duration);

        if (Application.isPlaying)
        {
            EditorGUILayout.LabelField("Seconds", ((Timeline)target).Seconds.ToString("0.00"));
        }

        EditorGUILayout.Space();

        DrawTimeline();
        DrawButtons();
        DrawSelected();

        EditorGUILayout.Space();

        EditorGUILayout.PropertyField(_tracks,     true);
        EditorGUILayout.PropertyField(_events, true);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawTimeline()
    {
        var trackCount = _tracks.arraySize;
        var rowCount   = trackCount + _events.arraySize;
        var area       = GUILayoutUtility.GetRect(0f, RulerHeight + RowHeight * rowCount, GUILayout.ExpandWidth(true));
        var controlId  = GUIUtility.GetControlID(FocusType.Passive);
        var evt        = Event.current;

        if (_dragMode != DragMode.None && GUIUtility.hotControl != controlId)
        {
            _dragMode = DragMode.None;
        }

        // NOTE:
        // The rect is a dummy in Layout and Used.
        if (evt.type == EventType.Layout || evt.type == EventType.Used || area.width <= Padding * 2f)
        {
            return;
        }

        var viewEndSec   = _dragMode == DragMode.None ? GetViewEndSec() : _dragViewEndSec;
        var view         = new View(area, viewEndSec, controlId);
        var minorStepSec = GetMajorStepSec(view.PixelsPerSec) / MinorDivision;
        var isRepaint    = evt.type == EventType.Repaint;

        if (isRepaint)
        {
            DrawBackground(view, minorStepSec);
        }

        for (var i = 0; i < rowCount; i++)
        {
            var row = new Rect(area.x, area.y + RulerHeight + RowHeight * i, area.width, RowHeight);

            if (i < trackCount)
            {
                DoTrack(view, row, i);
            }
            else
            {
                DoTimeEvent(view, row, i - trackCount);
            }
        }

        if (isRepaint && Application.isPlaying)
        {
            var playheadX = view.ToX((float)((Timeline)target).Seconds);

            EditorGUI.DrawRect(new Rect(playheadX, area.y, 2f, area.height), PlayheadColor);
        }

        if (GUIUtility.hotControl == controlId)
        {
            switch (evt.GetTypeForControl(controlId))
            {
                case EventType.MouseDrag:
                    Drag(view, minorStepSec);
                    evt.Use();
                    break;

                case EventType.MouseUp:
                    _dragMode             = DragMode.None;
                    GUIUtility.hotControl = 0;
                    evt.Use();
                    break;
            }
        }
        else if (evt.type == EventType.MouseDown && evt.button == 0 && area.Contains(evt.mousePosition))
        {
            Select(Kind.None, 0);
            evt.Use();
        }
    }

    private void DrawBackground(in View view, double minorStepSec)
    {
        var area      = view.Area;
        var rowsY     = area.y + RulerHeight;
        var rowsH     = area.height - RulerHeight;
        var tickCount = (int)Math.Min(view.EndSec / minorStepSec + 0.0001d, MaxTickCount);

        EditorGUI.DrawRect(area, BackColor);
        EditorGUI.DrawRect(new Rect(area.x, area.y, area.width, RulerHeight), RulerColor);

        for (var i = 0; i <= tickCount; i++)
        {
            var sec = i * minorStepSec;
            var x   = view.ToX((float)sec);

            if (i % MinorDivision != 0)
            {
                EditorGUI.DrawRect(new Rect(x, rowsY - MinorTickHeight, 1f, MinorTickHeight), TickColor);
                continue;
            }

            EditorGUI.DrawRect(new Rect(x, area.y, 1f, RulerHeight), TickColor);
            EditorGUI.DrawRect(new Rect(x, rowsY,  1f, rowsH),       GridColor);

            var label  = new GUIContent(sec.ToString("0.##"));
            var labelW = LabelStyle.CalcSize(label).x;

            if (x + LabelOffset + labelW <= area.xMax)
            {
                GUI.Label(new Rect(x + LabelOffset, area.y, labelW, RulerHeight), label, LabelStyle);
            }
        }

        // NOTE:
        // Darken the outside of 0 - durationSec. Timeline never reaches there.
        var startX = view.ToX(0f);
        var endX   = Mathf.Max(view.ToX(_duration.floatValue), startX);

        EditorGUI.DrawRect(new Rect(area.x, rowsY, startX - area.x,  rowsH), OutsideColor);
        EditorGUI.DrawRect(new Rect(endX,   rowsY, area.xMax - endX, rowsH), OutsideColor);
    }

    private void DoTrack(in View view, Rect row, int index)
    {
        var track     = _tracks.GetArrayElementAtIndex(index);
        var startSec  = track.FindPropertyRelative(nameof(Timeline.Track.startSec)).floatValue;
        var endSec    = track.FindPropertyRelative(nameof(Timeline.Track.endSec  )).floatValue;
        var startX    = view.ToX(startSec);
        var barW      = Mathf.Max(view.ToX(endSec) - startX, MinBarWidth);
        var bar       = new Rect(startX, row.y + BarMargin, barW, row.height - BarMargin * 2f);
        var hitW      = Mathf.Max(barW, MinHitWidth);
        var hit       = new Rect(bar.center.x - hitW * 0.5f, row.y, hitW, row.height);
        var edgeW     = Mathf.Min(EdgeWidth, hitW / 3f);
        var startEdge = new Rect(hit.x,            hit.y, edgeW,             hit.height);
        var endEdge   = new Rect(hit.xMax - edgeW, hit.y, edgeW,             hit.height);
        var body      = new Rect(hit.x + edgeW,    hit.y, hitW - edgeW * 2f, hit.height);
        var evt       = Event.current;

        switch (evt.type)
        {
            case EventType.Repaint:
            {
                if (IsSelected(Kind.Track, index))
                {
                    EditorGUI.DrawRect(row, SelectedRowColor);
                    EditorGUI.DrawRect(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), SelectedColor);
                }

                EditorGUI.DrawRect(bar, TrackColor);

                var name  = track.FindPropertyRelative(nameof(Timeline.Track.name)).stringValue;
                var from  = track.FindPropertyRelative(nameof(Timeline.Track.from)).floatValue;
                var to    = track.FindPropertyRelative(nameof(Timeline.Track.to  )).floatValue;
                var label = string.IsNullOrEmpty(name) ? $"Track {index}" : name;

                DrawLabel(row, bar.x + LabelOffset, row.xMax - LabelOffset, $"{label}  {from:0.##} -> {to:0.##}");

                EditorGUIUtility.AddCursorRect(startEdge, MouseCursor.ResizeHorizontal);
                EditorGUIUtility.AddCursorRect(endEdge,   MouseCursor.ResizeHorizontal);
                EditorGUIUtility.AddCursorRect(body,      MouseCursor.MoveArrow);
                break;
            }

            case EventType.MouseDown when evt.button == 0 && row.Contains(evt.mousePosition):
            {
                Select(Kind.Track, index);

                if (hit.Contains(evt.mousePosition))
                {
                    var dragMode = startEdge.Contains(evt.mousePosition) ? DragMode.ResizeStart
                                 : endEdge  .Contains(evt.mousePosition) ? DragMode.ResizeEnd
                                 :                                         DragMode.Move;

                    BeginDrag(view, dragMode, startSec, endSec);
                }

                evt.Use();
                break;
            }
        }
    }

    private void DoTimeEvent(in View view, Rect row, int index)
    {
        var timeEvent = _events.GetArrayElementAtIndex(index);
        var timeSec   = timeEvent.FindPropertyRelative(nameof(Timeline.TimeEvent.timeSec)).floatValue;
        var x         = view.ToX(timeSec);
        var half      = MarkerSize * 0.5f;
        var line      = new Rect(x - 1f,   row.y + BarMargin,     2f,         row.height - BarMargin * 2f);
        var marker    = new Rect(x - half, row.center.y - half,   MarkerSize, MarkerSize);
        var hit       = new Rect(x - MinHitWidth * 0.5f, row.y,   MinHitWidth, row.height);
        var evt       = Event.current;

        switch (evt.type)
        {
            case EventType.Repaint:
            {
                if (IsSelected(Kind.TimeEvent, index))
                {
                    EditorGUI.DrawRect(row, SelectedRowColor);
                    EditorGUI.DrawRect(new Rect(marker.x - 1f, marker.y - 1f, marker.width + 2f, marker.height + 2f), SelectedColor);
                }

                EditorGUI.DrawRect(line,   TimeEventColor);
                EditorGUI.DrawRect(marker, TimeEventColor);

                var name  = timeEvent.FindPropertyRelative(nameof(Timeline.TimeEvent.name)).stringValue;
                var label = string.IsNullOrEmpty(name) ? $"Event {index}" : name;

                DrawLabel(row, x + MarkerSize, x - MarkerSize, $"{label}  {timeSec:0.##}s");

                EditorGUIUtility.AddCursorRect(hit, MouseCursor.MoveArrow);
                break;
            }

            case EventType.MouseDown when evt.button == 0 && row.Contains(evt.mousePosition):
            {
                Select(Kind.TimeEvent, index);

                if (hit.Contains(evt.mousePosition))
                {
                    BeginDrag(view, DragMode.Move, timeSec, timeSec);
                }

                evt.Use();
                break;
            }
        }
    }

    // NOTE:
    // Draws at x. If the label sticks out of the row, draws it right-aligned to flippedXMax instead.
    private static void DrawLabel(Rect row, float x, float flippedXMax, string text)
    {
        var label  = new GUIContent(text);
        var labelW = LabelStyle.CalcSize(label).x;

        if (row.xMax < x + labelW)
        {
            x = Mathf.Max(flippedXMax - labelW, row.x);
        }

        GUI.Label(new Rect(x, row.y, labelW, row.height), label, LabelStyle);
    }

    private void BeginDrag(in View view, DragMode dragMode, float startSec, float endSec)
    {
        _dragMode       = dragMode;
        _dragMouseX     = Event.current.mousePosition.x;
        _dragStartSec   = startSec;
        _dragEndSec     = endSec;
        _dragViewEndSec = view.EndSec;
        _isDragMoved    = false;

        GUIUtility.hotControl = view.ControlId;
    }

    private void Drag(in View view, double minorStepSec)
    {
        var mouseX = Event.current.mousePosition.x;

        // NOTE:
        // Do not round the values by a click with a slight mouse move.
        if (!_isDragMoved && Mathf.Abs(mouseX - _dragMouseX) < DragThreshold)
        {
            return;
        }

        _isDragMoved = true;

        var array = GetSelectedArray();

        if (array == null || array.arraySize <= _selectedIndex)
        {
            return;
        }

        var element  = array.GetArrayElementAtIndex(_selectedIndex);
        var deltaSec = (mouseX - _dragMouseX) / view.PixelsPerSec;
        var stepSec  = EditorGUI.actionKey ? minorStepSec : RoundStepSec;
        var limitSec = Mathf.Max(_duration.floatValue, 0f);

        if (_selectedKind == Kind.TimeEvent)
        {
            var timeSec = element.FindPropertyRelative(nameof(Timeline.TimeEvent.timeSec));

            timeSec.floatValue = Mathf.Clamp(Snap(_dragStartSec + deltaSec, stepSec), 0f, limitSec);
        }
        else
        {
            var startSec = element.FindPropertyRelative(nameof(Timeline.Track.startSec));
            var endSec   = element.FindPropertyRelative(nameof(Timeline.Track.endSec  ));

            switch (_dragMode)
            {
                case DragMode.Move:
                    var lengthSec = _dragEndSec - _dragStartSec;
                    var movedSec  = Mathf.Clamp(Snap(_dragStartSec + deltaSec, stepSec), 0f, Mathf.Max(limitSec - lengthSec, 0f));

                    startSec.floatValue = movedSec;
                    endSec  .floatValue = movedSec + lengthSec;
                    break;

                case DragMode.ResizeStart:
                    startSec.floatValue = Mathf.Clamp(Snap(_dragStartSec + deltaSec, stepSec), 0f, Mathf.Max(_dragEndSec, 0f));
                    break;

                case DragMode.ResizeEnd:
                    endSec.floatValue = Mathf.Clamp(Snap(_dragEndSec + deltaSec, stepSec), _dragStartSec, Mathf.Max(limitSec, _dragStartSec));
                    break;
            }
        }

        Repaint();
    }

    private static float Snap(float sec, double stepSec)
    {
        return (float)(Math.Round(sec / stepSec) * stepSec);
    }

    private float GetViewEndSec()
    {
        var viewEndSec = Mathf.Max(_duration.floatValue, MinViewSec);

        for (var i = 0; i < _tracks.arraySize; i++)
        {
            var track = _tracks.GetArrayElementAtIndex(i);

            viewEndSec = Mathf.Max(viewEndSec, track.FindPropertyRelative(nameof(Timeline.Track.startSec)).floatValue);
            viewEndSec = Mathf.Max(viewEndSec, track.FindPropertyRelative(nameof(Timeline.Track.endSec  )).floatValue);
        }

        for (var i = 0; i < _events.arraySize; i++)
        {
            var timeEvent = _events.GetArrayElementAtIndex(i);

            viewEndSec = Mathf.Max(viewEndSec, timeEvent.FindPropertyRelative(nameof(Timeline.TimeEvent.timeSec)).floatValue);
        }

        return viewEndSec;
    }

    // NOTE:
    // Returns the smallest of 1, 2, 5 x 10^n seconds that keeps the major ticks apart enough.
    private static double GetMajorStepSec(float pixelsPerSec)
    {
        var stepSec = 0d;

        for (var exponent = MinStepExponent; exponent <= MaxStepExponent; exponent++)
        {
            foreach (var factor in StepFactors)
            {
                stepSec = factor * Math.Pow(10d, exponent);

                if (MinMajorTickPixels <= stepSec * pixelsPerSec)
                {
                    return stepSec;
                }
            }
        }

        return stepSec;
    }

    private void DrawButtons()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Add Track", EditorStyles.miniButton))
            {
                AddTrack();
            }

            if (GUILayout.Button("Add Event", EditorStyles.miniButton))
            {
                AddTimeEvent();
            }

            using (new EditorGUI.DisabledScope(_selectedKind == Kind.None))
            {
                if (GUILayout.Button("Duplicate", EditorStyles.miniButton))
                {
                    GetSelectedArray().InsertArrayElementAtIndex(_selectedIndex);
                    Select(_selectedKind, _selectedIndex + 1);
                }

                if (GUILayout.Button("Delete", EditorStyles.miniButton))
                {
                    GetSelectedArray().DeleteArrayElementAtIndex(_selectedIndex);
                    Select(Kind.None, 0);
                }
            }
        }
    }

    // NOTE:
    // A new array element is a copy of the last one (or zero-filled), not the field initializers of the class.
    // So set the defaults and clear the copied listeners here.
    private void AddTrack()
    {
        var defaults = new Timeline.Track();
        var index    = _tracks.arraySize;

        _tracks.arraySize = index + 1;

        var track = _tracks.GetArrayElementAtIndex(index);

        track.FindPropertyRelative(nameof(Timeline.Track.name    )).stringValue         = "Track";
        track.FindPropertyRelative(nameof(Timeline.Track.startSec)).floatValue          = defaults.startSec;
        track.FindPropertyRelative(nameof(Timeline.Track.endSec  )).floatValue          = defaults.endSec;
        track.FindPropertyRelative(nameof(Timeline.Track.from    )).floatValue          = defaults.from;
        track.FindPropertyRelative(nameof(Timeline.Track.to      )).floatValue          = defaults.to;
        track.FindPropertyRelative(nameof(Timeline.Track.curve   )).animationCurveValue = defaults.curve;
        track.FindPropertyRelative(nameof(Timeline.Track.updated )).FindPropertyRelative(PersistentCalls)?.ClearArray();

        Select(Kind.Track, index);
    }

    private void AddTimeEvent()
    {
        var index = _events.arraySize;

        _events.arraySize = index + 1;

        var timeEvent = _events.GetArrayElementAtIndex(index);

        timeEvent.FindPropertyRelative(nameof(Timeline.TimeEvent.name   )).stringValue = "Event";
        timeEvent.FindPropertyRelative(nameof(Timeline.TimeEvent.timeSec)).floatValue  = 0f;
        timeEvent.FindPropertyRelative(nameof(Timeline.TimeEvent.reached)).FindPropertyRelative(PersistentCalls)?.ClearArray();

        Select(Kind.TimeEvent, index);
    }

    private void DrawSelected()
    {
        var array = GetSelectedArray();

        if (array == null || array.arraySize <= _selectedIndex)
        {
            return;
        }

        var title    = _selectedKind == Kind.Track ? "Track" : "Event";
        var property = array.GetArrayElementAtIndex(_selectedIndex);
        var end      = property.GetEndProperty();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"{title} {_selectedIndex}", EditorStyles.boldLabel);

        // NOTE:
        // Draw the children directly, without the foldout of the element.
        for (var hasNext = property.NextVisible(true); hasNext && !SerializedProperty.EqualContents(property, end); hasNext = property.NextVisible(false))
        {
            EditorGUILayout.PropertyField(property, true);
        }
    }

    private SerializedProperty GetSelectedArray()
    {
        return _selectedKind switch
        {
            Kind.Track     => _tracks,
            Kind.TimeEvent => _events,
            _              => null
        };
    }

    private bool IsSelected(Kind kind, int index)
    {
        return _selectedKind == kind && _selectedIndex == index;
    }

    // NOTE:
    // Call Event.Use() after this. The controls of the selected element change in the middle of the frame.
    private void Select(Kind kind, int index)
    {
        _selectedKind  = kind;
        _selectedIndex = index;

        GUIUtility.keyboardControl = 0;
    }
}}