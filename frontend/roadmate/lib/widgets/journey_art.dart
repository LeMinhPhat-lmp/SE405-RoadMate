part of '../main.dart';

/// Locally painted landscapes for the planner and trips without cover photos.
/// The road is decorative and never represents a recorded GPS route.
enum _Scene { forest, coast, dusk }

_Scene _sceneFor(_Json trip) {
  final key = (trip['id'] ?? trip['title'] ?? '').toString();
  final seed = key.codeUnits.fold(0, (sum, code) => sum + code);
  return _Scene.values[seed % _Scene.values.length];
}

class _Landscape extends StatelessWidget {
  const _Landscape({this.scene = _Scene.forest, this.compact = false});
  final _Scene scene;
  final bool compact;
  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: RepaintBoundary(
      child: CustomPaint(
        painter: _PassPainter(scene, compact),
        size: Size.infinite,
      ),
    ),
  );
}

class _PassPainter extends CustomPainter {
  const _PassPainter(this.scene, this.compact);
  final _Scene scene;
  final bool compact;

  @override
  void paint(Canvas canvas, Size size) {
    if (size.isEmpty) return;
    final (sky, glow, far, mid, near, deep) = switch (scene) {
      _Scene.forest => (
        0xff56bbaf,
        0xffffe7a5,
        0xff80b6a0,
        0xff398f80,
        0xff146556,
        0xff073e39,
      ),
      _Scene.coast => (
        0xff7abbd7,
        0xffffe0ad,
        0xff8fbaca,
        0xff498aa7,
        0xff29657c,
        0xff133c52,
      ),
      _Scene.dusk => (
        0xffe48e75,
        0xffffdda0,
        0xffcf8372,
        0xff9b6270,
        0xff624962,
        0xff302d49,
      ),
    };
    final rect = Offset.zero & size;
    canvas.save();
    canvas.clipRect(rect);
    canvas.drawRect(
      rect,
      Paint()
        ..shader = LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [Color(sky), Color(glow)],
          stops: const [0, .57],
        ).createShader(rect),
    );
    final scale = size.height / 180;
    final width = size.width / scale;
    canvas.scale(scale);
    canvas.translate(compact ? width * .54 - 228 : width - 330, 0);
    final left = compact ? 228 - width * .54 : 330 - width;
    final right = left + width;
    final paint = Paint();
    void shape(ui.Path path, int tint) =>
        canvas.drawPath(path, paint..color = Color(tint));
    void stroke(ui.Path path, int tint, double thickness) => canvas.drawPath(
      path,
      Paint()
        ..color = Color(tint)
        ..style = PaintingStyle.stroke
        ..strokeWidth = thickness
        ..strokeCap = StrokeCap.round,
    );
    void line(
      double x,
      double y,
      double dx,
      double dy,
      int tint,
      double thickness,
    ) => stroke(
      ui.Path()
        ..moveTo(x, y)
        ..relativeLineTo(dx, dy),
      tint,
      thickness,
    );
    const sun = Offset(244, 49);
    for (final radius in [46.0, 36.0, 27.0]) {
      canvas.drawCircle(
        sun,
        radius,
        paint..color = Color(radius == 27 ? 0xffffefa9 : 0x33fffad3),
      );
    }
    for (final c in [
      (186.0, 44.0, 31.0),
      (271.0, 35.0, 24.0),
      (251.0, 55.0, 42.0),
      (150.0, 26.0, 26.0),
    ]) {
      line(c.$1, c.$2, c.$3, 0, 0x88fff6d5, 1.6);
      line(c.$1 + 6, c.$2 - 3, c.$3 * .46, 0, 0x88fff6d5, 1);
    }
    for (final (x, y) in [(207.0, 24.0), (219.0, 31.0), (201.0, 35.0)]) {
      stroke(
        ui.Path()
          ..moveTo(x - 4, y - 1.5)
          ..quadraticBezierTo(x - 1, y - 1.6, x, y + 1)
          ..quadraticBezierTo(x + 1, y - 1, x + 4, y - 2),
        deep,
        .95,
      );
    }
    // Broken ridgelines recede toward the light at the pass.
    void ridge(int tint, List<(double, double)> points) {
      final p = ui.Path()
        ..moveTo(left, 180)
        ..lineTo(left, points.first.$2);
      for (final (x, y) in points) {
        p.lineTo(x, y);
      }
      shape(
        p
          ..lineTo(right, points.last.$2)
          ..lineTo(right, 180)
          ..close(),
        tint,
      );
    }

    ridge(far, [
      (0, 65),
      (131, 55),
      (178, 73),
      (195, 60),
      (211, 69),
      (228, 62),
      (246, 76),
      (280, 48),
      (296, 63),
      (325, 45),
      (400, 56),
    ]);
    ridge(mid, [
      (0, 55),
      (108, 34),
      (157, 68),
      (172, 66),
      (211, 87),
      (235, 91),
      (258, 81),
      (272, 80),
      (302, 58),
      (336, 74),
    ]);
    if (scene == _Scene.coast) {
      canvas.drawRect(
        Rect.fromLTRB(left, 89, right, 180),
        paint..color = const Color(0xff68baba),
      );
      for (int i = 0; i < 14; i++) {
        line(
          194 + i * 17 % 71,
          91 + i * 1.6,
          8 + i * 13 % 23,
          0,
          0x99ffedc6,
          1,
        );
      }
    }
    ridge(near, [
      (0, 70),
      (127, 57),
      (191, 94),
      (239, 105),
      (272, 100),
      (314, 75),
      (370, 57),
    ]);
    void pine(double x, double base, double h, int tint) {
      final top = base - h;
      final p = ui.Path()..moveTo(x, top);
      for (final side in [1.0, -1.0]) {
        p
          ..moveTo(x, top)
          ..lineTo(x + side * h * .12, top + h * .42)
          ..relativeLineTo(-side * h * .055, 0)
          ..lineTo(x + side * h * .178, top + h * .69)
          ..relativeLineTo(-side * h * .084, -h * .018)
          ..lineTo(x + side * h * .23, base - h * .08)
          ..lineTo(x, base - h * .1)
          ..close();
      }
      shape(p, tint);
      line(x, base - h * .24, 0, h * .24, tint, h * .045);
    }

    for (int i = 0; i < 18; i++) {
      pine(143 + i * 4, 82 + i * 1.55, 10 + (i * 17 % 13).toDouble(), near);
      pine(267 + i * 4, 103 - i * 1.35, 12 + (i * 13 % 21).toDouble(), near);
    }
    shape(
      ui.Path()
        ..moveTo(left, 85)
        ..lineTo(140, 86)
        ..quadraticBezierTo(185, 122, 233, 110)
        ..quadraticBezierTo(316, 107, 355, 84)
        ..lineTo(right, 90)
        ..lineTo(right, 180)
        ..lineTo(left, 180)
        ..close(),
      deep,
    );
    // Road edges converge at the far bend. Shorter centre markings suggest depth.
    final road = ui.Path()
      ..moveTo(234, 100)
      ..cubicTo(193, 106, 311, 108, 260, 125)
      ..cubicTo(232, 135, 216, 142, 302, 182)
      ..lineTo(192, 182)
      ..cubicTo(150, 135, 221, 131, 251, 121)
      ..cubicTo(298, 109, 188, 107, 234, 100)
      ..close();
    stroke(road, 0xffffda8a, 3);
    shape(road, 0xff345253);
    stroke(
      ui.Path()
        ..moveTo(199, 181)
        ..cubicTo(155, 134, 230, 130, 254, 122),
      0xfff8efe1,
      1.3,
    );
    stroke(
      ui.Path()
        ..moveTo(293, 181)
        ..cubicTo(213, 144, 221, 136, 259, 124),
      0xfff8efe1,
      1.3,
    );
    for (final (x, y, dx, dy, w) in [
      (242.0, 178.0, -15.0, -12.0, 3.0),
      (219.0, 159.0, -5.0, -8.0, 2.0),
      (214.0, 146.0, 2.0, -4.0, 1.5),
      (221.0, 137.0, 7.0, -4.0, 1.2),
      (236.0, 130.0, 9.0, -3.0, 1.0),
      (253.0, 124.0, 5.0, -2.0, .8),
    ]) {
      line(x, y, dx, dy, 0xffffd174, w);
    }
    for (final (x, b, h) in [
      (328.0, 149.0, 102.0),
      (307.0, 143.0, 65.0),
      (291.0, 131.0, 39.0),
      (166.0, 146.0, 75.0),
      (182.0, 134.0, 43.0),
      (191.0, 132.0, 29.0),
    ]) {
      pine(x, b, h, deep);
    }
    for (final (x, y, h) in [
      (279.0, 159.0, 14.0),
      (259.0, 144.0, 10.0),
      (254.0, 135.0, 7.0),
      (173.0, 155.0, 14.0),
      (187.0, 138.0, 8.0),
    ]) {
      line(x, y, 0, -h, 0xfff7e4be, h * .21);
      line(x, y - h * .69, 0, -h * .13, 0xffe87542, h * .21);
    }
    canvas.restore();
  }

  @override
  bool shouldRepaint(_PassPainter old) =>
      old.scene != scene || old.compact != compact;
}

/// Contrast stays behind the copy while the landscape remains visible at right.
class _JourneyBanner extends StatelessWidget {
  const _JourneyBanner({
    required this.child,
    this.onTap,
    this.scene = _Scene.forest,
  });
  final Widget child;
  final _Scene scene;
  final VoidCallback? onTap;
  @override
  Widget build(BuildContext context) {
    final largeText = MediaQuery.textScalerOf(context).scale(14) > 17;
    final base = switch (scene) {
      _Scene.forest => const Color(0xff063f37),
      _Scene.coast => const Color(0xff103d51),
      _Scene.dusk => const Color(0xff3a2944),
    };
    return ClipRRect(
      borderRadius: BorderRadius.circular(22),
      child: Stack(
        children: [
          Positioned.fill(child: _Landscape(scene: scene)),
          Positioned.fill(
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  colors: [
                    base,
                    base.withValues(alpha: .95),
                    base.withValues(alpha: 0),
                  ],
                  stops: largeText ? const [0, .55, 1] : const [0, .34, .74],
                ),
              ),
            ),
          ),
          Material(
            color: Colors.transparent,
            child: InkWell(
              onTap: onTap,
              child: Container(
                width: double.infinity,
                padding: const EdgeInsets.all(20),
                child: child,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _IconTile extends StatelessWidget {
  const _IconTile(this.icon, {this.color, this.size = 42});
  final IconData icon;
  final Color? color;
  final double size;
  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final tint = color ?? scheme.primary;
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
        color: tint.withValues(
          alpha: scheme.brightness == Brightness.dark ? 0.17 : 0.10,
        ),
        borderRadius: BorderRadius.circular(size * .33),
      ),
      child: Icon(icon, color: tint, size: size * .53),
    );
  }
}
