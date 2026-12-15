using UnityEngine;

namespace SimpleTimelines {
public abstract class ParameterFader<T> : MonoBehaviour where T : class, new()
{
    [field: SerializeField] public T From { get; private set; } = new();
    [field: SerializeField] public T To   { get; private set; } = new();

    protected abstract T Target { get; }

    public void Fade(float t)
    {
        var target = Target;

        if (target == null)
        {
            return;
        }

        ParameterLerp.Lerp(From, To, target, t);
    }

    [ContextMenu(nameof(CopyTargetToFrom))]
    private void CopyTargetToFrom()
    {
        CopyTarget(From);
    }

    [ContextMenu(nameof(CopyTargetToTo))]
    private void CopyTargetToTo()
    {
        CopyTarget(To);
    }

    private void CopyTarget(T destination)
    {
        var target = Target;

        if (target == null)
        {
            Debug.LogWarning($"{GetType().Name}: Target is not set.", this);
            return;
        }

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, nameof(CopyTarget));
#endif
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(target), destination);
    }
}}