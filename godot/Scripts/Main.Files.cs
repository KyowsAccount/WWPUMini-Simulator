using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Abrir, salvar e arrastar arquivos <c>.asm</c>/<c>.hex</c>.</summary>
public partial class Main
{
    private void OnOpenFileSelected(string path) => LoadFileFromPath(path);

    private void OnFilesDropped(string[] files)
    {
        if (files.Length > 0)
        {
            LoadFileFromPath(files[0]);
        }
    }

    private void LoadFileFromPath(string path)
    {
        if (!File.Exists(path))
        {
            _traceBottomPanel.AppendNote($"Arquivo não encontrado: {path}");
            return;
        }

        string content;
        try
        {
            content = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _traceBottomPanel.AppendNote($"Não foi possível ler '{Path.GetFileName(path)}': {ex.Message}");
            return;
        }

        SetRunning(false);
        _keyboardIn2Mask = 0;
        string ext = Path.GetExtension(path);
        if (ext.Equals(".hex", StringComparison.OrdinalIgnoreCase))
        {
            HexLoadResult res = _host.LoadHex(content, out string disasm, path);
            if (res.Success)
            {
                _editorPanel.Text = disasm;
                _traceBottomPanel.Rebuild();
                UpdateFileStatusLabel(path);
            }

            _editorPanel.ShowHexLoadStatus(res);
            RefreshAllViews(forceAllCenterTabs: true);
            return;
        }

        _editorPanel.Text = content;
        _host.AssembleAndLoad(content, path);
        UpdateFileStatusLabel(path);
        RefreshAllViews(forceAllCenterTabs: true);
    }

    private void OnSaveFileSelected(string path)
    {
        bool assembleAfterSave = _assembleAfterSave;
        _assembleAfterSave = false;
        string ext = Path.GetExtension(path);
        try
        {
            if (ext.Equals(".hex", StringComparison.OrdinalIgnoreCase))
            {
                AssemblyResult res = _host.AssembleOnly(_editorPanel.Text);
                if (!res.Success)
                {
                    _traceBottomPanel.AppendNote("Não foi possível exportar .hex: corrija os erros de montagem.");
                    return;
                }

                File.WriteAllText(path, HexLoader.Export(res.Words) + "\n", Encoding.UTF8);
            }
            else
            {
                if (string.IsNullOrEmpty(ext))
                {
                    path += ".asm";
                }

                File.WriteAllText(path, _editorPanel.Text, Encoding.UTF8);
                _host.CurrentFilePath = path;
                UpdateFileStatusLabel(path);
                if (assembleAfterSave)
                {
                    OnAssembleAndLoadPressed();
                }
            }
        }
        catch (Exception ex)
        {
            _traceBottomPanel.AppendNote($"Erro ao salvar '{Path.GetFileName(path)}': {ex.Message}");
        }
    }

    private void UpdateFileStatusLabel(string path) =>
        _fileStatusLabel.Text = $"Arquivo: {Path.GetFileName(path)}";
}
