using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace SoloMangasNative
{
    /// <summary>
    /// Neve caindo por cima do tema Natal vermelho.
    ///
    /// Setenta flocos reciclados, pincéis congelados e um timer de 33 ms: o custo
    /// é fixo e não há alocação por quadro. A posição é determinística (semente
    /// fixa), então a cena é a mesma a cada abertura do app.
    /// </summary>
    public sealed class SnowOverlay : Canvas
    {
        private sealed class Flake
        {
            public Ellipse Shape;
            public double X;
            public double Y;
            public double Speed;
            public double Phase;
            public double Amplitude;
        }

        private static readonly SolidColorBrush[] FlakeBrushes =
        {
            Frozen(0x46), Frozen(0x6E), Frozen(0x96), Frozen(0xC4),
        };

        private static SolidColorBrush Frozen(byte alpha)
        {
            var b = new SolidColorBrush(Color.FromArgb(alpha, 0xFF, 0xF4, 0xF6));
            b.Freeze();
            return b;
        }

        private readonly Flake[] _flakes;
        private readonly DispatcherTimer _timer;
        private readonly Random _random = new Random(20261225);
        private double _width = 1;
        private double _height = 1;
        private double _time;

        public SnowOverlay(int count = 70)
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            Background = Brushes.Transparent;

            _flakes = new Flake[Math.Max(1, count)];
            for (var i = 0; i < _flakes.Length; i++)
            {
                var size = 1.1 + _random.NextDouble() * 2.7;
                var shape = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = FlakeBrushes[_random.Next(FlakeBrushes.Length)],
                    IsHitTestVisible = false,
                };
                Children.Add(shape);

                _flakes[i] = new Flake
                {
                    Shape = shape,
                    X = _random.NextDouble(),
                    Y = _random.NextDouble(),
                    Speed = 0.010 + _random.NextDouble() * 0.026,
                    Phase = _random.NextDouble() * Math.PI * 2,
                    Amplitude = 0.006 + _random.NextDouble() * 0.018,
                };
            }

            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(33),
            };
            _timer.Tick += (_, _) => Step();

            Loaded += (_, _) =>
            {
                Resize();
                _timer.Start();
            };
            Unloaded += (_, _) => _timer.Stop();
            SizeChanged += (_, _) => Resize();
        }

        private void Resize()
        {
            _width = Math.Max(1, ActualWidth);
            _height = Math.Max(1, ActualHeight);
            foreach (var f in _flakes) Place(f);
        }

        private void Step()
        {
            _time += 0.033;
            if (_width <= 1 || _height <= 1) Resize();

            foreach (var f in _flakes)
            {
                f.Y += f.Speed;
                if (f.Y > 1.04)
                {
                    f.Y = -0.04;
                    f.X = _random.NextDouble();
                }

                f.X += Math.Sin(_time * 1.4 + f.Phase) * f.Amplitude;
                if (f.X < -0.02) f.X = 1.02;
                else if (f.X > 1.02) f.X = -0.02;

                Place(f);
            }
        }

        private void Place(Flake f)
        {
            SetLeft(f.Shape, f.X * _width);
            SetTop(f.Shape, f.Y * _height);
        }
    }
}
