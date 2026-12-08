using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Utilities;

public sealed class PagedDirectory<TItem, TCursor> : ObservableObject where TItem : class where TCursor : class
{
    private readonly DirectoryPageSource<TItem, TCursor> _source;
    private readonly SocialOperation _operation;
    private readonly string _fallbackKey;
    private readonly HashSet<object> _keys = new();
    private long? _session;
    private string _scope = string.Empty;
    private TCursor? _next;
    private long _generation;
    private bool _refreshRequested;
    private bool _canRetry = true;
    private bool _isLoading;
    private bool _hasConfirmedPage;
    private string _error = string.Empty;

    internal event EventHandler? PageApplying;

    internal event EventHandler? PageApplied;

    public ObservableCollection<TItem> Items { get; } = new();

    public IAsyncRelayCommand LoadMoreCommand { get; }

    public bool HasMore => _next is not null;

    public bool IsLoading => _isLoading;

    public bool IsConfirmedEmpty => _hasConfirmedPage && !IsLoading && Items.Count == 0 && Error.Length == 0;

    public string Error
    {
        get
        {
            return _error;
        }
        private set
        {
            SetProperty(ref _error, value);
        }
    }

    internal PagedDirectory(DirectoryPageSource<TItem, TCursor> source, SocialOperation operation, string fallbackKey)
    {
        _source = source;
        _operation = operation;
        _fallbackKey = fallbackKey;
        LoadMoreCommand = new AsyncRelayCommand(LoadMoreAsync, () => HasMore && _canRetry && !IsLoading);
    }

    internal void PreserveSelection(Func<TItem?> read, Action<TItem?> select)
    {
        object? key = null;
        PageApplying += (_, _) => key = read() is { } item ? _source.Key(item) : null;
        PageApplied += (_, _) => select(Items.FirstOrDefault(item => Equals(_source.Key(item), key)));
    }

    internal Task RefreshAsync(long session, string scope = "")
    {
        if (session != _session || scope != _scope)
        {
            Reset();
        }

        _session = session;
        _scope = scope;
        _generation++;
        _refreshRequested = true;
        return IsLoading ? Task.CompletedTask : DrainRefreshesAsync();
    }

    internal void Reset()
    {
        _generation++;
        _session = null;
        _scope = string.Empty;
        _refreshRequested = false;
        _canRetry = true;
        _hasConfirmedPage = false;
        SetCursor(null);
        Items.Clear();
        _keys.Clear();
        Error = string.Empty;
        OnPropertyChanged(nameof(IsConfirmedEmpty));
    }

    private async Task LoadMoreAsync()
    {
        if (!IsLoading && _canRetry && _next is { } cursor && _session is { } session)
        {
            await ReadAsync(session, cursor);
            await DrainRefreshesAsync();
        }
    }

    private async Task DrainRefreshesAsync()
    {
        while (!IsLoading && _refreshRequested && _session is { } session)
        {
            _refreshRequested = false;
            await ReadAsync(session, null);
        }
    }

    private async Task ReadAsync(long session, TCursor? cursor)
    {
        long generation = _generation;
        string scope = _scope;
        if (_operation.IsCurrent(session))
        {
            SetLoading(true);
            try
            {
                ClientResult<DirectoryPage<TItem, TCursor>> result = await Task.Run(
                    () => ReadPage(session, scope, cursor));
                ApplyReply(result, (session, generation), (scope, cursor is not null));
            }
            catch (FaultException<ServiceFault> ex) when (ex.Detail is { } fault
                && !string.IsNullOrWhiteSpace(fault.ErrorCode) && !string.IsNullOrWhiteSpace(fault.MessageKey))
            {
                var result = ClientResult<DirectoryPage<TItem, TCursor>>.BusinessFailure(
                    fault.ErrorCode, fault.MessageKey);
                ApplyReply(result, (session, generation), (scope, cursor is not null));
            }
            catch (Exception ex)
            {
                if (generation == _generation && _operation.IsCurrent(session))
                {
                    ApplyReadException(ex);
                }
            }
            finally
            {
                if (_session == session && !_operation.IsCurrent(session))
                {
                    Reset();
                }
                SetLoading(false);
            }
        }
    }

    private void ApplyReadException(Exception ex)
    {
        FailureKind failure = CommunicationFailureClassifier.Classify(ex);
        if (failure == FailureKind.Unexpected)
        {
            Exception cause = ex.GetBaseException();
            ClientDiagnostics.Log.UnexpectedFailure(nameof(ReadAsync), cause.GetType().Name, cause.HResult);
        }

        ApplyFailure(ClientResult<DirectoryPage<TItem, TCursor>>.TechnicalFailure(failure));
    }

    private void ApplyReply(ClientResult<DirectoryPage<TItem, TCursor>> result, (long Session, long Generation) read,
        (string Scope, bool Append) page)
    {
        if (read.Generation == _generation && _operation.Check(result, read.Session))
        {
            ApplyResult(result, page.Scope, page.Append);
        }
    }

    private ClientResult<DirectoryPage<TItem, TCursor>> ReadPage(long session, string scope, TCursor? cursor)
    {
        return _operation.Run(session, token => _source.Read((token, scope, cursor)));
    }

    private void ApplyResult(ClientResult<DirectoryPage<TItem, TCursor>> result, string scope, bool append)
    {
        if (!result.IsSuccess)
        {
            ApplyFailure(result);
        }
        else if (result.Value is not { } page || !IsValid(page, scope, append))
        {
            ApplyFailure(ClientResult<DirectoryPage<TItem, TCursor>>.TechnicalFailure(
                FailureKind.SerializationFailure));
        }
        else
        {
            ApplyPage(page, append);
        }
    }

    private bool IsValid(DirectoryPage<TItem, TCursor> page, string scope, bool append)
    {
        return page.Items is { Count: <= DirectoryPageLimits.MaximumSize }
            && page.Items.All(item => item is not null && _source.Key(item) is not null)
            && page.Items.Select(_source.Key).Distinct().Count() == page.Items.Count
            && (page.NextCursor is null || HasExpectedCursor(page, scope, append));
    }

    private bool HasExpectedCursor(DirectoryPage<TItem, TCursor> page, string scope, bool append)
    {
        return page.NextCursor is { } next && page.Items.Count == DirectoryPageLimits.DefaultSize
            && _source.MatchesCursor(next, page.Items[^1], scope)
            && (!append || !page.Items.All(item => _keys.Contains(_source.Key(item) ?? string.Empty)));
    }

    private void ApplyPage(DirectoryPage<TItem, TCursor> page, bool append)
    {
        PageApplying?.Invoke(this, EventArgs.Empty);
        if (!append)
        {
            Items.Clear();
            _keys.Clear();
        }

        foreach (TItem item in page.Items)
        {
            if (_source.Key(item) is { } key && _keys.Add(key))
            {
                Items.Add(item);
            }
        }

        _canRetry = true;
        _hasConfirmedPage = true;
        Error = string.Empty;
        SetCursor(page.NextCursor);
        PageApplied?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyFailure(ClientResult<DirectoryPage<TItem, TCursor>> result)
    {
        _canRetry = result.IsConnectionFailure;
        Error = _operation.Error(result, _fallbackKey);
        OnPropertyChanged(nameof(IsConfirmedEmpty));
        LoadMoreCommand.NotifyCanExecuteChanged();
    }

    private void SetLoading(bool value)
    {
        SetProperty(ref _isLoading, value, nameof(IsLoading));
        OnPropertyChanged(nameof(IsConfirmedEmpty));
        LoadMoreCommand.NotifyCanExecuteChanged();
    }

    private void SetCursor(TCursor? value)
    {
        _next = value;
        OnPropertyChanged(nameof(HasMore));
        LoadMoreCommand.NotifyCanExecuteChanged();
    }
}
