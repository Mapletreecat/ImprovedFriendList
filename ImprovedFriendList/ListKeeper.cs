using System;
using System.Collections.Generic;

namespace ImprovedFriendList;

public sealed class ListKeeper(Func<GameList?> find, IFriendWindow window)
{
    private static readonly ListState Empty = new() { Times = new int[GameList.MaxFriends] };

    private ListState _loaded = Empty;
    private ListState? _shown;
    private ListState? _shownBeforeAnswer;
    private int _count;
    private int _inGroup;
    private int _candidate;
    private bool _wasEmpty;
    private bool _inPage;
    private (byte Numbers, byte Texts) _changed;

    private bool _redrawLater;

    public bool Holding { get; private set; }

    public (int Loaded, int Total)? Progress => Holding ? (_loaded.Count, _count) : null;

    public void BeforeRequest(bool keep)
    {
        _candidate = 0;
        _wasEmpty = false;
        if (_inPage)
        {
            Holding = false;
            return;
        }

        if (!keep || find() is not { } list)
            return;
        if (list.Complete || (Holding && list.Count == _count))
            _candidate = list.Count;
        _wasEmpty = list.Count == 0;
    }

    public void AfterRequest(bool sent, Func<byte[]?> remembered)
    {
        if (!sent)
            return;

        Holding = false;
        if ((_candidate == 0 && !_wasEmpty) || find() is not { Count: 0 } list)
            return;

        if (_candidate > 0)
        {
            list.SetCount(_candidate);
        }
        else
        {
            if (remembered() is not { } friends)
                return;
            list.Add(friends);
            if (list.Count == 0)
                return;
        }

        _count = list.Count;
        _loaded = Empty;
        Holding = true;
    }

    public void BeforePage()
    {
        if (!Holding)
            return;

        if (find() is not { } list)
        {
            Holding = false;
            return;
        }

        if (list.Count != _count)
        {
            Holding = false;
            if (list.Count != 0)
                list.Write(_loaded);
            return;
        }

        _changed = list.Changed;
        _shown = list.Read();
        _inGroup = _shown.GroupCount;
        _inPage = true;
        list.Write(_loaded);
    }

    public void AfterPage()
    {
        if (!_inPage)
            return;

        _inPage = false;
        var shown = _shown;
        _shown = null;
        if (shown is null)
            return;

        if (!Holding)
        {
            if (find() is { } finished && HasSameRows(finished))
            {
                window.Reload();
                if (window.Dragging)
                {
                    finished.Changed = _changed;
                    _redrawLater = true;
                }
            }

            return;
        }

        if (find() is not { } list)
        {
            Holding = false;
            return;
        }

        _loaded = list.Read();
        var rows = new Dictionary<ulong, int>();
        for (var row = 0; row < shown.Count; row++)
            rows[shown.Id(row)] = row;
        for (var row = 0; row < _loaded.Count; row++)
        {
            if (rows.TryGetValue(_loaded.Id(row), out var shownRow))
                shown.Update(shownRow, _loaded, row);
        }

        list.Write(shown);
        HoldRedraw(list);
    }

    public void BeforeAnswer(ulong id)
    {
        _shownBeforeAnswer = null;
        if (!Holding || _inPage || find() is not { } list || list.Count != _count)
            return;

        _changed = list.Changed;
        _inGroup = list.GroupCount;
        var shown = list.Read();
        if (shown.Find(id) >= 0 || _loaded.Find(id) < 0)
            return;

        _shownBeforeAnswer = shown;
        list.Write(_loaded);
    }

    public void AfterAnswer(ulong id)
    {
        if (!Holding || _inPage || find() is not { } list)
            return;

        if (_shownBeforeAnswer is { } before)
        {
            _shownBeforeAnswer = null;
            _loaded = list.Read();
            list.Write(before);
            HoldRedraw(list);
            return;
        }

        if (list.Count != _count)
            return;

        var shown = list.Read();
        var row = shown.Find(id);
        var loadedRow = _loaded.Find(id);
        if (row >= 0 && loadedRow >= 0)
            _loaded.Update(loadedRow, shown, row);
        HoldRedraw(list);
    }

    public void Update()
    {
        if (!_redrawLater || (window.Dragging && find() is { } list && HasSameRows(list)))
            return;
        Redraw();
    }

    private void HoldRedraw(GameList list)
    {
        if (!HasSameRows(list))
            return;
        list.Changed = _changed;
        window.Reload();
    }

    private bool HasSameRows(GameList list)
        => list.Count == _count && list.GroupCount == _inGroup && window.Shows(_count, _inGroup);

    private void Redraw()
    {
        _redrawLater = false;
        if (find() is { } list)
            list.Changed = (1, 1);
    }

    public void Finished() => Holding = false;

    public void Release()
    {
        if (Holding && find() is { } list && list.Count == _count)
            list.Write(_loaded);
        Holding = false;
        if (_redrawLater)
            Redraw();
    }

    public void Abandon()
    {
        Holding = false;
        _inPage = false;
        _shown = null;
        _shownBeforeAnswer = null;
    }
}
