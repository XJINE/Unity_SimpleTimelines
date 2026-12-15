using SimpleTimelines;
using UnityEngine;

public class Sample : MonoBehaviour
{
    [System.Serializable]
    public class DataSet
    {
        public float  floatA;
        public float  floatB;
        public int    intC;
        public double doubleD;
        public bool   boolE;
    }

    [field: SerializeField] public DataSet Data { get; private set; }

    public void EventHandler()
    {
        Debug.Log($"{Data.floatA},  {Data.floatB}, {Data.intC}, {Data.doubleD}, {Data.boolE}");
    }

    public void OnGUI()
    {
        var timeLine = FindAnyObjectByType<Timeline>();

        GUILayout.Label($"{timeLine.Seconds} / {timeLine.TimelineT}");
        GUILayout.Label($"{nameof(Data.floatA) } : {Data.floatA }");
        GUILayout.Label($"{nameof(Data.floatB) } : {Data.floatB }");
        GUILayout.Label($"{nameof(Data.intC)   } : {Data.intC   }");
        GUILayout.Label($"{nameof(Data.doubleD)} : {Data.doubleD}");
        GUILayout.Label($"{nameof(Data.boolE)  } : {Data.boolE  }");
    }
}