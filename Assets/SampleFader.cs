using SimpleTimelines;

public class SampleFader : ParameterFader<Sample.DataSet>
{
    private Sample _sample;

    protected override Sample.DataSet Target
    {
        get
        {
            if (_sample == null)
            {
                _sample = FindAnyObjectByType<Sample>();
            }
            return _sample != null ? _sample.Data : null;
        }
    }
}