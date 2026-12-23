using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BookCatalog.Controls
{
    /// <summary>
    /// Контейнер-декоратор с непрерывной кривизной углов (суперэллиптическое скругление
    /// по алгоритму Figma corner smoothing / Daniel Furse).
    /// Заменяет стандартный <see cref="Border"/>, у которого дуги окружности образуют
    /// резкий скачок кривизны в точке стыка с прямой гранью.
    /// <para>
    /// Поддерживает однородную заливку (<see cref="Background"/>), тонкую рамку
    /// (<see cref="BorderBrush"/>, <see cref="BorderThickness"/>), внутренние отступы
    /// (<see cref="Padding"/>) и точную обрезку дочернего содержимого (например, обложек книг)
    /// по внутреннему контуру (<see cref="ClipChildToBounds"/>).
    /// </para>
    /// </summary>
    public class SquircleBorder : Decorator
    {
        /// <summary>Кисть заливки контейнера.</summary>
        public static readonly DependencyProperty BackgroundProperty =
            DependencyProperty.Register(
                nameof(Background),
                typeof(Brush),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Кисть контура (рамки) контейнера.</summary>
        public static readonly DependencyProperty BorderBrushProperty =
            DependencyProperty.Register(
                nameof(BorderBrush),
                typeof(Brush),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Толщина контура в аппаратно-независимых единицах (DIP).</summary>
        public static readonly DependencyProperty BorderThicknessProperty =
            DependencyProperty.Register(
                nameof(BorderThickness),
                typeof(double),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(0.0,
                    FrameworkPropertyMetadataOptions.AffectsMeasure |
                    FrameworkPropertyMetadataOptions.AffectsArrange |
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Базовый радиус скругления углов (DIP).</summary>
        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(
                nameof(CornerRadius),
                typeof(double),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(0.0,
                    FrameworkPropertyMetadataOptions.AffectsArrange |
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// Коэффициент сглаживания углов от 0 (обычная дуга окружности) до 1.
        /// Значение 0,6 соответствует непрерывному скруглению iOS / Figma.
        /// </summary>
        public static readonly DependencyProperty CornerSmoothingProperty =
            DependencyProperty.Register(
                nameof(CornerSmoothing),
                typeof(double),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(0.6,
                    FrameworkPropertyMetadataOptions.AffectsArrange |
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Внутренние отступы вокруг дочернего элемента.</summary>
        public static readonly DependencyProperty PaddingProperty =
            DependencyProperty.Register(
                nameof(Padding),
                typeof(Thickness),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(new Thickness(0),
                    FrameworkPropertyMetadataOptions.AffectsMeasure |
                    FrameworkPropertyMetadataOptions.AffectsArrange));

        /// <summary>
        /// Если <c>true</c>, дочерний элемент (например, фотография обложки) обрезается
        /// строго по внутреннему сглаженному контуру контейнера.
        /// </summary>
        public static readonly DependencyProperty ClipChildToBoundsProperty =
            DependencyProperty.Register(
                nameof(ClipChildToBounds),
                typeof(bool),
                typeof(SquircleBorder),
                new FrameworkPropertyMetadata(false,
                    FrameworkPropertyMetadataOptions.AffectsArrange |
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Кисть заливки.</summary>
        public Brush? Background
        {
            get => (Brush?)GetValue(BackgroundProperty);
            set => SetValue(BackgroundProperty, value);
        }

        /// <summary>Кисть рамки.</summary>
        public Brush? BorderBrush
        {
            get => (Brush?)GetValue(BorderBrushProperty);
            set => SetValue(BorderBrushProperty, value);
        }

        /// <summary>Толщина рамки.</summary>
        public double BorderThickness
        {
            get => (double)GetValue(BorderThicknessProperty);
            set => SetValue(BorderThicknessProperty, value);
        }

        /// <summary>Базовый радиус угла.</summary>
        public double CornerRadius
        {
            get => (double)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        /// <summary>Сглаживание угла (по умолчанию 0,6).</summary>
        public double CornerSmoothing
        {
            get => (double)GetValue(CornerSmoothingProperty);
            set => SetValue(CornerSmoothingProperty, value);
        }

        /// <summary>Внутренние отступы.</summary>
        public Thickness Padding
        {
            get => (Thickness)GetValue(PaddingProperty);
            set => SetValue(PaddingProperty, value);
        }

        /// <summary>Флаг обрезки дочернего содержимого по внутреннему контуру.</summary>
        public bool ClipChildToBounds
        {
            get => (bool)GetValue(ClipChildToBoundsProperty);
            set => SetValue(ClipChildToBoundsProperty, value);
        }

        /// <summary>
        /// Вычисляет требуемый размер контейнера с учётом толщины рамки и внутренних отступов.
        /// </summary>
        protected override Size MeasureOverride(Size constraint)
        {
            double bt = Math.Max(0.0, BorderThickness);
            Thickness pad = Padding;
            double horizontal = bt * 2.0 + Math.Max(0.0, pad.Left) + Math.Max(0.0, pad.Right);
            double vertical = bt * 2.0 + Math.Max(0.0, pad.Top) + Math.Max(0.0, pad.Bottom);

            UIElement? child = Child;
            if (child == null)
                return new Size(horizontal, vertical);

            Size innerConstraint = new Size(
                double.IsInfinity(constraint.Width) ? double.PositiveInfinity : Math.Max(0.0, constraint.Width - horizontal),
                double.IsInfinity(constraint.Height) ? double.PositiveInfinity : Math.Max(0.0, constraint.Height - vertical));

            child.Measure(innerConstraint);
            Size desired = child.DesiredSize;
            return new Size(desired.Width + horizontal, desired.Height + vertical);
        }

        /// <summary>
        /// Размещает дочерний элемент внутри рамки и, если включён
        /// <see cref="ClipChildToBounds"/>, назначает точную геометрию обрезки.
        /// </summary>
        protected override Size ArrangeOverride(Size arrangeSize)
        {
            double bt = Math.Max(0.0, BorderThickness);
            Thickness pad = Padding;

            Rect childRect = new Rect(
                bt + Math.Max(0.0, pad.Left),
                bt + Math.Max(0.0, pad.Top),
                Math.Max(0.0, arrangeSize.Width - bt * 2.0 - Math.Max(0.0, pad.Left) - Math.Max(0.0, pad.Right)),
                Math.Max(0.0, arrangeSize.Height - bt * 2.0 - Math.Max(0.0, pad.Top) - Math.Max(0.0, pad.Bottom)));

            UIElement? child = Child;
            if (child != null)
            {
                child.Arrange(childRect);

                if (ClipChildToBounds && childRect.Width > 0 && childRect.Height > 0)
                {
                    double innerRadius = Math.Max(0.0, CornerRadius - bt - Math.Min(pad.Left, pad.Top));
                    // Если внутренние отступы нулевые, обрезаем точно по внутреннему краю рамки.
                    if (pad.Left == 0 && pad.Top == 0 && pad.Right == 0 && pad.Bottom == 0)
                    {
                        innerRadius = Math.Max(0.0, CornerRadius - bt);
                    }
                    child.Clip = BuildSquircleGeometry(
                        0.0, 0.0,
                        childRect.Width, childRect.Height,
                        innerRadius,
                        CornerSmoothing);
                }
                else
                {
                    child.Clip = null;
                }
            }

            return arrangeSize;
        }

        /// <summary>
        /// Отрисовывает заливку и контур со сглаженной геометрией углов.
        /// Обводка смещается внутрь на половину толщины пера (<c>bt / 2</c>),
        /// чтобы тонкая линия в 1 DIP никогда не обрезалась по границам элемента.
        /// </summary>
        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width;
            double h = RenderSize.Height;
            if (w <= 0.0 || h <= 0.0)
                return;

            Brush? bg = Background;
            Brush? border = BorderBrush;
            double bt = Math.Max(0.0, BorderThickness);

            bool hasStroke = border != null && bt > 0.0;
            if (bg == null && !hasStroke)
                return;

            double inset = hasStroke ? bt * 0.5 : 0.0;
            double innerW = Math.Max(0.0, w - inset * 2.0);
            double innerH = Math.Max(0.0, h - inset * 2.0);
            double radius = Math.Max(0.0, CornerRadius - inset);

            Geometry geometry = BuildSquircleGeometry(inset, inset, innerW, innerH, radius, CornerSmoothing);

            Pen? pen = null;
            if (hasStroke && border != null)
            {
                pen = new Pen(border, bt)
                {
                    LineJoin = PenLineJoin.Round
                };
                if (pen.CanFreeze)
                    pen.Freeze();
            }

            dc.DrawGeometry(bg, pen, geometry);
        }

        /// <summary>
        /// Строит замороженную <see cref="StreamGeometry"/> прямоугольника с непрерывной
        /// кривизной углов: каждый угол состоит из переходной кубической кривой Безье,
        /// центральной дуги окружности и симметричной выходной кривой Безье.
        /// </summary>
        /// <param name="ox">Смещение начала координат по оси X.</param>
        /// <param name="oy">Смещение начала координат по оси Y.</param>
        /// <param name="w">Ширина контура.</param>
        /// <param name="h">Высота контура.</param>
        /// <param name="cornerRadius">Базовый радиус скругления.</param>
        /// <param name="cornerSmoothing">Сглаживание угла в диапазоне [0; 1].</param>
        /// <returns>Замороженная геометрия, готовая к отрисовке и обрезке.</returns>
        public static Geometry BuildSquircleGeometry(
            double ox,
            double oy,
            double w,
            double h,
            double cornerRadius,
            double cornerSmoothing = 0.6)
        {
            var geom = new StreamGeometry();
            if (w <= 0.0 || h <= 0.0)
            {
                geom.Freeze();
                return geom;
            }

            double budget = Math.Min(w, h) * 0.5;
            double r = Math.Clamp(cornerRadius, 0.0, budget);
            double s = Math.Clamp(cornerSmoothing, 0.0, 1.0);

            using (StreamGeometryContext ctx = geom.Open())
            {
                // При нулевом радиусе рисуем строгий прямоугольник.
                if (r <= 0.01)
                {
                    ctx.BeginFigure(new Point(ox, oy), true, true);
                    ctx.LineTo(new Point(ox + w, oy), true, false);
                    ctx.LineTo(new Point(ox + w, oy + h), true, false);
                    ctx.LineTo(new Point(ox, oy + h), true, false);
                    geom.Freeze();
                    return geom;
                }

                // Адаптируем коэффициент сглаживания, если угол близок к половине стороны.
                double p = Math.Min((1.0 + s) * r, budget);
                if ((1.0 + s) * r > budget)
                {
                    s = Math.Max(0.0, (budget / r) - 1.0);
                }

                double arcMeasureDeg = 90.0 * (1.0 - s);
                double arcSectionLength = Math.Sin(ToRadians(arcMeasureDeg * 0.5)) * r * Math.Sqrt(2.0);
                double angleAlphaDeg = (90.0 - arcMeasureDeg) * 0.5;
                double p3ToP4 = r * Math.Tan(ToRadians(angleAlphaDeg * 0.5));
                double angleBetaDeg = 45.0 * s;
                double c = p3ToP4 * Math.Cos(ToRadians(angleBetaDeg));
                double d = c * Math.Tan(ToRadians(angleBetaDeg));
                double b = (p - arcSectionLength - c - d) / 3.0;
                double a = 2.0 * b;

                // Старт: конец верхней прямой грани перед правым верхним углом.
                ctx.BeginFigure(new Point(ox + w - p, oy), true, true);

                // Правый верхний угол (по часовой стрелке).
                ctx.BezierTo(
                    new Point(ox + w - (p - a), oy),
                    new Point(ox + w - (p - a - b), oy),
                    new Point(ox + w - (p - a - b - c), oy + d),
                    true, true);
                ctx.ArcTo(
                    new Point(ox + w - d, oy + (p - a - b - c)),
                    new Size(r, r), 0, false, SweepDirection.Clockwise,
                    true, true);
                ctx.BezierTo(
                    new Point(ox + w, oy + (p - a - b)),
                    new Point(ox + w, oy + (p - a)),
                    new Point(ox + w, oy + p),
                    true, true);

                // Правая грань.
                ctx.LineTo(new Point(ox + w, oy + h - p), true, false);

                // Правый нижний угол.
                ctx.BezierTo(
                    new Point(ox + w, oy + h - (p - a)),
                    new Point(ox + w, oy + h - (p - a - b)),
                    new Point(ox + w - d, oy + h - (p - a - b - c)),
                    true, true);
                ctx.ArcTo(
                    new Point(ox + w - (p - a - b - c), oy + h - d),
                    new Size(r, r), 0, false, SweepDirection.Clockwise,
                    true, true);
                ctx.BezierTo(
                    new Point(ox + w - (p - a - b), oy + h),
                    new Point(ox + w - (p - a), oy + h),
                    new Point(ox + w - p, oy + h),
                    true, true);

                // Нижняя грань.
                ctx.LineTo(new Point(ox + p, oy + h), true, false);

                // Левый нижний угол.
                ctx.BezierTo(
                    new Point(ox + (p - a), oy + h),
                    new Point(ox + (p - a - b), oy + h),
                    new Point(ox + (p - a - b - c), oy + h - d),
                    true, true);
                ctx.ArcTo(
                    new Point(ox + d, oy + h - (p - a - b - c)),
                    new Size(r, r), 0, false, SweepDirection.Clockwise,
                    true, true);
                ctx.BezierTo(
                    new Point(ox, oy + h - (p - a - b)),
                    new Point(ox, oy + h - (p - a)),
                    new Point(ox, oy + h - p),
                    true, true);

                // Левая грань.
                ctx.LineTo(new Point(ox, oy + p), true, false);

                // Левый верхний угол.
                ctx.BezierTo(
                    new Point(ox, oy + (p - a)),
                    new Point(ox, oy + (p - a - b)),
                    new Point(ox + d, oy + (p - a - b - c)),
                    true, true);
                ctx.ArcTo(
                    new Point(ox + (p - a - b - c), oy + d),
                    new Size(r, r), 0, false, SweepDirection.Clockwise,
                    true, true);
                ctx.BezierTo(
                    new Point(ox + (p - a - b), oy),
                    new Point(ox + (p - a), oy),
                    new Point(ox + p, oy),
                    true, true);
            }

            geom.Freeze();
            return geom;
        }

        private static double ToRadians(double degrees) => degrees * (Math.PI / 180.0);
    }
}
