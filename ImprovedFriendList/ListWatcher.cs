using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Component.GUI;
using GameFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace ImprovedFriendList;

internal sealed unsafe class ListWatcher : IDisposable
{
    public const string CheckedGameVersion = "2026.11.25.0000.0000";

    private const int PageSize = 10;

    private const int PageStart = 0x0A;
    private const int PageRequest = 0x0D;
    private const int PageEntries = 0x10;
    private const int EntrySize = 0x70;

    private const int ListRequest = 0x19;

    private const int WriteNameFunction = 16;

    private const int AnswerFunction = 9;

    private readonly IFramework _framework;
    private readonly IGameInteropProvider _interop;
    private readonly IPluginLog _log;

    private Hook<RequestDelegate>? _request;
    private Hook<AddPageDelegate>? _addPage;
    private Hook<FinishDelegate>? _finish;
    private Hook<AnswerDelegate>? _answer;
    private readonly ListKeeper _keeper;
    private readonly FriendWindow _window = new();
    private volatile bool _wantsKeep;
    private readonly FriendMemory _memory;
    private volatile bool _wantsRemember;
    private bool _keep;
    private bool _remember;
    private bool _tried;

    public (int Loaded, int? Total)? Progress
    {
        get
        {
            if (!_keep)
                return null;
            if (_keeper.Progress is { } progress)
                return progress;
            return FindList() is { Complete: false, Count: > 0 } list ? (list.Count, null) : null;
        }
    }

    public Action? Loaded { get; set; }

    public ListWatcher(string folder, IFramework framework, IGameInteropProvider interop, IPluginLog log)
    {
        _framework = framework;
        _interop = interop;
        _log = log;
        _keeper = new ListKeeper(FindList, _window);
        _memory = new FriendMemory(folder, CheckedGameVersion);
        _framework.Update += OnUpdate;
    }

    private delegate byte RequestDelegate(InfoProxyFriendList* list);

    private delegate void AddPageDelegate(InfoProxyFriendList* list, byte* page);

    private delegate void FinishDelegate(InfoProxyFriendList* list);

    private delegate nint AnswerDelegate(InfoProxyFriendList* list, nint answer, ulong id);

    public void Forget() => Safely(_memory.Forget);

    public string? Problem { get; private set; }

    public void Set(bool keep, bool remember)
    {
        _wantsKeep = keep;
        _wantsRemember = keep && remember;
    }

    public void Dispose()
    {
        _framework.Update -= OnUpdate;

        try
        {
            if (!_framework.IsFrameworkUnloading)
                _framework.RunOnFrameworkThread(TurnOff).Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex) when (ex is AggregateException or TaskCanceledException)
        {
            _log.Error(ex, "Could not hand the friends list back.");
        }

        _request?.Dispose();
        _addPage?.Dispose();
        _finish?.Dispose();
        _answer?.Dispose();
    }

    private static ulong Character => PlayerState.Instance()->ContentId;

    private void OnUpdate(IFramework framework)
    {
        if (_wantsKeep && !_tried)
            FindFunctions();
        if (_wantsKeep != _keep || _wantsRemember != _remember)
            Apply();
        if (_keep)
            Safely(_keeper.Update);
    }

    private void FindFunctions()
    {
        var list = InfoProxyFriendList.Instance();
        if (list == null)
            return;

        _tried = true;
        var version = GameFramework.Instance()->GameVersionString;
        if (version != CheckedGameVersion)
        {
            Problem = "Not checked for this game update yet.";
            _log.Warning($"Not watching: made for game version {CheckedGameVersion}, and this is {version}.");
            return;
        }

        try
        {
            var table = list->VirtualTable;
            _request = _interop.HookFromAddress<RequestDelegate>((nint)table->RequestData, OnRequest);
            _addPage = _interop.HookFromAddress<AddPageDelegate>((nint)table->AddPage, OnAddPage);
            _finish = _interop.HookFromAddress<FinishDelegate>((nint)table->EndRequest, OnFinish);
            _answer = _interop.HookFromAddress<AnswerDelegate>(((nint*)table)[AnswerFunction], OnAnswer);
        }
        catch (Exception ex)
        {
            Problem = "Couldn't reach the friends list.";
            _log.Error(ex, "Could not hook the friends list.");
            _request?.Dispose();
            _addPage?.Dispose();
            _finish?.Dispose();
            _answer?.Dispose();
            _request = null;
            _addPage = null;
            _finish = null;
            _answer = null;
        }
    }

    private void Apply()
    {
        if (_request is null || _addPage is null || _finish is null || _answer is null)
            return;

        var keep = _wantsKeep;
        if (!keep)
            Safely(_keeper.Release);
        if (keep)
        {
            _request.Enable();
            _addPage.Enable();
            _finish.Enable();
            _answer.Enable();
        }
        else
        {
            _request.Disable();
            _addPage.Disable();
            _finish.Disable();
            _answer.Disable();
        }

        _keep = keep;
        _remember = _wantsRemember;
    }

    private void TurnOff()
    {
        Set(false, false);
        Apply();
    }

    public static GameList? FindList()
    {
        var list = InfoProxyFriendList.Instance();
        var atk = RaptureAtkModule.Instance();
        if (list == null || atk == null)
            return null;

        var numbers = atk->GetNumberArrayData(list->NumberArrayIndex);
        var texts = atk->GetStringArrayData(list->StringArrayIndex);
        var writeName = (delegate* unmanaged<InfoProxyFriendList*, StringArrayData*, int, nint, void>)(*(nint**)list)[WriteNameFunction];
        var found = new GameList(
            (nint)list,
            (nint)numbers,
            (nint)texts,
            (index, text) => texts->SetValue(index, (byte*)text, false),
            (index, entry) => writeName(list, texts, index, entry),
            (friends, count) => list->VirtualTable->AddData(list, friends, (uint)count));
        return found.IsExpected ? found : null;
    }

    private byte OnRequest(InfoProxyFriendList* list)
    {
        Safely(() => _keeper.BeforeRequest(_keep));
        var sent = _request!.Original(list);
        Safely(() => _keeper.AfterRequest(sent != 0, () => _remember ? _memory.Load(Character) : null));
        return sent;
    }

    private void OnAddPage(InfoProxyFriendList* list, byte* page)
    {
        Safely(() =>
        {
            _keeper.BeforePage();
            var start = *(ushort*)(page + PageStart);
            if (_remember && page[PageRequest] == ((byte*)list)[ListRequest] && (start == 0 || start == list->EntryCount))
                _memory.Arrived(Character, start == 0, new ReadOnlySpan<byte>(page + PageEntries, PageSize * EntrySize));
        });

        var holding = _keeper.Holding;
        _addPage!.Original(list, page);
        if (holding && !_keeper.Holding)
            Loaded?.Invoke();
        Safely(_keeper.AfterPage);
    }

    private void OnFinish(InfoProxyFriendList* list)
    {
        _finish!.Original(list);
        Safely(() =>
        {
            _keeper.Finished();
            if (_remember && _wantsRemember)
                Remember();
        });
    }

    private nint OnAnswer(InfoProxyFriendList* list, nint answer, ulong id)
    {
        Safely(() => _keeper.BeforeAnswer(id));
        var result = _answer!.Original(list, answer, id);
        Safely(() => _keeper.AfterAnswer(id));
        return result;
    }

    private void Remember()
    {
        if (FindList()?.Read() is not { } state)
            return;
        try
        {
            _memory.Save(Character, [.. Enumerable.Range(0, state.Count).Select(state.Id)]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warning(ex, "Could not save the friends list.");
        }
    }

    private void Safely(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            _keeper.Abandon();
            _wantsKeep = false;
            Problem = "Stopped keeping friends visible after an error.";
            _log.Error(ex, "Could not follow the friends list.");
        }
    }
}
