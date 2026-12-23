using UnityEngine;

namespace SimpleTimelines {
public class TimelinePlayer : MonoBehaviour
{
    [SerializeField] private Timeline timeline;
    [SerializeField] private bool     playOnEnable = true;
    [SerializeField] private bool     loop;

    public bool IsPlaying { get; private set; }

    private void Reset()
    {
        timeline = GetComponent<Timeline>();
        enabled  = false;
    }

    private void OnEnable()
    {
        if (playOnEnable)
        {
            Play();
        }
    }

    private void OnDisable()
    {
        IsPlaying = false;
    }

    private void Update()
    {
        if (!IsPlaying)
        {
            return;
        }

        var seconds = timeline.Seconds + Time.deltaTime;

        timeline.Advance(seconds);

        if (!timeline.IsFinished)
        {
            return;
        }

        if (loop && 0f < timeline.Duration)
        {
            timeline.Seek(0);
            timeline.Advance((seconds - timeline.Duration) % timeline.Duration);
            return;
        }

        IsPlaying = false;
    }

    [ContextMenu(nameof(Play))]
    public void Play()
    {
        timeline.Seek(0);
        IsPlaying = true;
    }

    [ContextMenu(nameof(Pause))]
    public void Pause()
    {
        IsPlaying = false;
    }

    [ContextMenu(nameof(Resume))]
    public void Resume()
    {
        IsPlaying = true;
    }

    public void Seek(float seconds)
    {
        timeline.Seek(seconds);
    }
}}