using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SpellingDrill.Models;
using SpellingDrill.Services;

namespace SpellingDrill.ViewModels;

public partial class ImportViewModel : ObservableObject
{
    private readonly ImportService _importService;

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private int _newCount;
    [ObservableProperty] private int _conflictCount;
    [ObservableProperty] private int _skippedCount;
    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private bool _hasConflicts;
    [ObservableProperty] private string _selectedFilePath = "";
    [ObservableProperty] private string _jsonText = "";

    public ObservableCollection<string> SkippedReasons { get; } = new();
    public ObservableCollection<ImportService.ConflictInfo> Conflicts { get; } = new();

    private List<Word>? _newWords;
    private List<ImportService.ConflictInfo>? _conflicts;

    public ImportViewModel(ImportService importService)
    {
        _importService = importService;
    }

    [RelayCommand]
    private void SelectFile()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            Title = "选择词条导入文件",
        };

        if (dlg.ShowDialog() == true)
        {
            SelectedFilePath = dlg.FileName;
            LoadParseResult(_importService.ParseAndValidateJson(dlg.FileName));
        }
    }

    [RelayCommand]
    private void ParsePastedJson()
    {
        SelectedFilePath = "已粘贴 JSON 文本";
        LoadParseResult(_importService.ParseAndValidateJsonContent(JsonText));
    }

    private void LoadParseResult(ImportService.ParseResult result)
    {
        if (!result.Success)
        {
            StatusText = result.Error ?? "未知错误";
            ResetPreview();
            return;
        }

        var (newWords, conflicts) = _importService.DetectConflicts(result.ValidWords);
        _newWords = newWords;
        _conflicts = conflicts;

        NewCount = newWords.Count;
        ConflictCount = conflicts.Count;
        SkippedCount = result.SkippedCount;
        HasData = true;
        HasConflicts = conflicts.Count > 0;

        SkippedReasons.Clear();
        foreach (var r in result.SkippedReasons)
            SkippedReasons.Add(r);

        Conflicts.Clear();
        foreach (var c in conflicts)
            Conflicts.Add(c);

        StatusText = $"待新增: {NewCount} 条，冲突: {ConflictCount} 条，跳过: {SkippedCount} 条";
    }

    [RelayCommand]
    private void SkipConflicts()
    {
        if (_newWords is null) return;
        var result = _importService.ExecuteImport(_newWords, _conflicts ?? new(), "skip", SkippedCount, SkippedReasons.ToList());
        StatusText = result.ConflictedCount > 0
            ? $"成功导入 {result.NewCount} 条，跳过 {result.ConflictedCount} 条冲突，忽略 {result.SkippedCount} 条无效或重复词条。"
            : $"成功导入 {result.NewCount} 条，忽略 {result.SkippedCount} 条无效或重复词条。";
        ClearAfterImport();
    }

    [RelayCommand]
    private void OverwriteConflicts()
    {
        if (_newWords is null && _conflicts is null) return;
        var result = _importService.ExecuteImport(_newWords ?? new(), _conflicts ?? new(), "overwrite", SkippedCount, SkippedReasons.ToList());
        StatusText = $"成功导入 {result.NewCount} 条，覆盖 {result.ConflictedCount} 条，忽略 {result.SkippedCount} 条无效或重复词条。";
        ClearAfterImport();
    }

    [RelayCommand]
    private void GoBack()
    {
        NavigateBack?.Invoke();
    }

    private void ClearAfterImport()
    {
        ResetPreview();
        SelectedFilePath = "";
        JsonText = "";
    }

    private void ResetPreview()
    {
        HasData = false;
        HasConflicts = false;
        NewCount = 0;
        ConflictCount = 0;
        SkippedCount = 0;
        Conflicts.Clear();
        SkippedReasons.Clear();
        _newWords = null;
        _conflicts = null;
    }

    public Action? NavigateBack;
}
