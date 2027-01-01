using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// User interface graphics of a page: one recording per <see cref="PdfPanelGraphicsLayer"/> and their composite.
/// </summary>
internal sealed class PdfPanelPageGraphics
{
#if NETSTANDARD2_0
    private static readonly int LayerCount = Enum.GetValues(typeof(PdfPanelGraphicsLayer)).Length;
#else
    private static readonly int LayerCount = Enum.GetValues<PdfPanelGraphicsLayer>().Length;
#endif

    private readonly PdfCommandRecorder?[] _layers = new PdfCommandRecorder?[LayerCount];
    private readonly PdfRectangle?[] _layerAreas = new PdfRectangle?[LayerCount];
    private readonly List<PdfRectangle> _pendingAreas = [];
    private bool _isWholePagePending;

    /// <summary>
    /// Composite of all layers, in layer order, or <see langword="null"/> if every layer is empty.
    /// </summary>
    public PdfCommandRecorder? Recording { get; private set; }

    /// <summary>
    /// Whether any layer was updated since the last <see cref="Compose"/>.
    /// </summary>
    public bool IsUpdated => _isWholePagePending || _pendingAreas.Count > 0;

    /// <summary>
    /// Areas the last <see cref="Compose"/> changed, in page space, or <see langword="null"/> for the whole page.
    /// </summary>
    public PdfRectangle[]? UpdatedAreas { get; private set; }

    /// <summary>
    /// Whether every layer is empty.
    /// </summary>
    public bool IsEmpty => Array.TrueForAll(_layers, IsLayerEmpty);

    /// <summary>
    /// Replaces the recording of <paramref name="layer"/>, which draws inside <paramref name="area"/>, in page space, or
    /// anywhere on the page when it is <see langword="null"/>.
    /// </summary>
    public void SetRecording(PdfPanelGraphicsLayer layer, PdfCommandRecorder? recording, PdfRectangle? area)
    {
        var layerIndex = (int)layer;

        if (ReferenceEquals(_layers[layerIndex], recording))
        {
            return;
        }

        if (_layers[layerIndex] != null)
        {
            AddPendingArea(_layerAreas[layerIndex]);
        }

        if (recording != null)
        {
            AddPendingArea(area);
        }

        _layers[layerIndex] = recording;
        _layerAreas[layerIndex] = area;
    }

    /// <summary>
    /// Records <see cref="Recording"/> from the layers, and sets <see cref="UpdatedAreas"/> to what changed since the last
    /// time.
    /// </summary>
    public void Compose()
    {
        Recording = null;
        UpdatedAreas = _isWholePagePending ? null : _pendingAreas.ToArray();
        _isWholePagePending = false;
        _pendingAreas.Clear();

        if (IsEmpty)
        {
            return;
        }

        PdfCommandRecorder recorder = new();

        foreach (PdfCommandRecorder? layer in _layers)
        {
            if (layer != null)
            {
                recorder.Process(new DrawGroupCommand(layer));
            }
        }

        Recording = recorder;
    }

    private void AddPendingArea(PdfRectangle? area)
    {
        if (area == null)
        {
            _isWholePagePending = true;
        }
        else
        {
            _pendingAreas.Add(area.Value);
        }
    }

    private static bool IsLayerEmpty(PdfCommandRecorder? layer) => layer == null;
}
