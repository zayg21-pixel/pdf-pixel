using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Measures the speed of a movement from its last moments.
/// </summary>
internal sealed class PdfPanelVelocityTracker
{
    private static readonly TimeSpan MeasuredTime = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Time without a movement after which the fingers rest.
    /// </summary>
    private static readonly TimeSpan RestTime = TimeSpan.FromMilliseconds(50);

    private readonly Queue<Sample> _samples = [];
    private Sample _lastSample;

    /// <summary>
    /// Starts a new movement at <paramref name="position"/>.
    /// </summary>
    public void Start(in PdfPoint position, ref readonly TimeSpan time)
    {
        _samples.Clear();
        Add(position, in time);
    }

    public void Add(in PdfPoint position, ref readonly TimeSpan time)
    {
        _lastSample = new Sample(position, in time);
        _samples.Enqueue(_lastSample);

        while (_samples.Count > 2 && time - _samples.Peek().Time > MeasuredTime)
        {
            _samples.Dequeue();
        }
    }

    /// <summary>
    /// Returns the speed along each axis per second, zero when the movement rested before <paramref name="time"/>.
    /// </summary>
    public PdfPoint GetVelocity(ref readonly TimeSpan time)
    {
        if (_samples.Count < 2 || time - _lastSample.Time > RestTime)
        {
            return PdfPoint.Empty;
        }

        Sample firstSample = _samples.Peek();
        var duration = (float)(_lastSample.Time - firstSample.Time).TotalSeconds;

        if (duration <= 0)
        {
            return PdfPoint.Empty;
        }

        return new PdfPoint(
            (_lastSample.Position.X - firstSample.Position.X) / duration,
            (_lastSample.Position.Y - firstSample.Position.Y) / duration);
    }

    private readonly struct Sample
    {
        public Sample(in PdfPoint position, ref readonly TimeSpan time)
        {
            Position = position;
            Time = time;
        }

        public PdfPoint Position { get; }

        public TimeSpan Time { get; }
    }
}
