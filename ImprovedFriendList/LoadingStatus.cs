namespace ImprovedFriendList;

public sealed class LoadingStatus
{
    public const float Stay = 0.8f;
    public const float Fade = 0.6f;

    public const float Patience = 10f;

    private (int Loaded, int? Total)? _last;
    private float _sinceChange;
    private float _sinceEnd;
    private bool _ending;
    private bool _gaveUp;

    public string Text { get; private set; } = string.Empty;

    public bool IsLoading { get; private set; }

    public float? Progress { get; private set; }

    public float Alpha { get; private set; }

    public void Update((int Loaded, int? Total)? loading, int count, int? found, float seconds)
    {
        if (loading is { } now)
        {
            if (_last != loading)
            {
                _sinceChange = 0;
                _gaveUp = false;
            }
            else
            {
                _sinceChange += seconds;
            }

            _last = loading;
            _ending = false;
            _gaveUp |= _sinceChange >= Patience;
            if (!_gaveUp)
            {
                Text = now.Total is { } total ? $"Updating {now.Loaded}/{total}" : $"Loading {now.Loaded}...";
                Progress = now.Total is > 0 and var all ? float.Clamp((float)now.Loaded / all, 0, 1) : null;
                IsLoading = true;
                Alpha = 1;
                return;
            }
        }
        else if (_last is { } last)
        {
            _last = null;
            _ending = !_gaveUp && count > 0;
            _gaveUp = false;
            _sinceEnd = 0;
            Text = last.Total is null ? $"Loaded {count}" : $"Updated {count}";
            Progress = last.Total is null ? null : 1;
            IsLoading = true;
        }
        else if (_ending)
        {
            _sinceEnd += seconds;
        }

        if (found is { } matches)
        {
            _ending = false;
            Text = matches == 0 ? "None found" : $"{matches} found";
            Progress = null;
            IsLoading = false;
            Alpha = 1;
            return;
        }

        Alpha = _ending ? float.Clamp(1 - ((_sinceEnd - Stay) / Fade), 0, 1) : 0;
        _ending &= Alpha > 0;
    }
}
