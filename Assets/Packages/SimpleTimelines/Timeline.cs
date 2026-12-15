using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace SimpleTimelines {
public class Timeline : MonoBehaviour
{
    [Serializable]
    public class Track
    {
        public string            name;
        public float             startSec = 0f;
        public float             endSec   = 1f;
        public float             from     = 0f;
        public float             to       = 1f;
        public AnimationCurve    curve    = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        public UnityEvent<float> updated;

        public float Evaluate(double seconds)
        {
            var progress = startSec < endSec
                         ? Mathf.Clamp01((float)((seconds - startSec) / (endSec - startSec)))
                         : 1f;

            return Mathf.LerpUnclamped(from, to, curve.Evaluate(progress));
        }
    }

    [Serializable]
    public class TimeEvent
    {
        public string     name;
        public float      timeSec;
        public UnityEvent reached;
    }

    [field: SerializeField] public float       Duration { get; private set; } = 10f;
    [field: SerializeField] public Track[]     Tracks   { get; private set; } = Array.Empty<Track>();
    [field: SerializeField] public TimeEvent[] Events   { get; private set; } = Array.Empty<TimeEvent>();

    public double Seconds     { get; private set; }
    public float  TimelineT   => 0f < Duration ? (float)(Seconds / Duration) : 1f;
    public bool   IsFinished  => Duration <= Seconds;

    private Track[]     _sortedTracks     = Array.Empty<Track>();
    private TimeEvent[] _sortedTimeEvents = Array.Empty<TimeEvent>();
    private bool        _includesPrevious = true;

    private void Awake()
    {
        SortTracksAndEvents();
    }

    private void OnValidate()
    {
        SortTracksAndEvents();
    }

    public void Advance(double seconds)
    {
        var previous = Seconds;
        var current  = Clamp(seconds);

        if (current < previous)
        {
            Seek(current);
            return;
        }

        var includesPrevious = _includesPrevious;

        _includesPrevious = false;
        Seconds           = current;

        foreach (var track in _sortedTracks)
        {
            if (current < track.startSec)
            {
                break;
            }

            if (!includesPrevious && track.endSec <= previous)
            {
                continue;
            }

            track.updated.Invoke(track.Evaluate(current));
        }

        foreach (var timeEvent in _sortedTimeEvents)
        {
            if (current < timeEvent.timeSec)
            {
                break;
            }

            var isPassed = includesPrevious ? timeEvent.timeSec <  previous
                                            : timeEvent.timeSec <= previous;

            if (!isPassed)
            {
                timeEvent.reached.Invoke();
            }
        }
    }

    public void Seek(double seconds)
    {
        Seconds           = Clamp(seconds);
        _includesPrevious = true;

        foreach (var track in _sortedTracks)
        {
            if (Seconds < track.startSec)
            {
                break;
            }

            track.updated.Invoke(track.Evaluate(Seconds));
        }
    }

    private void SortTracksAndEvents()
    {
        _sortedTracks     = Tracks.OrderBy(track     => track    .startSec).ToArray();
        _sortedTimeEvents = Events.OrderBy(timeEvent => timeEvent.timeSec ).ToArray();
    }

    private double Clamp(double seconds)
    {
        return Math.Clamp(seconds, 0d, Math.Max(0d, Duration));
    }
}}