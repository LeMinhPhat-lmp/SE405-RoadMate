part of '../main.dart';

/// Colors from the Figma "palette" frame.
class RoadMateColors {
  static const rideHeader = Color(0xff064b40);
  static const primary = Color(0xff0dc160);
  static const primaryDeep = Color(0xff087855);
  static const primarySoft = Color(0xffe7f8ee);
  static const ink = Color(0xff0f1f17);
  static const muted = Color(0xff66766d);
  static const surface = Color(0xfff4f7f5);
  static const violet = Color(0xff7c6cff);
  static const amber = Color(0xffffb547);
  static Color warningText(BuildContext context) =>
      Theme.of(context).brightness == Brightness.dark
      ? amber
      : const Color(0xff8a4800);
  static const coral = Color(0xffff6b6b);
  static const sky = Color(0xff38bdf8);
  static const danger = Color(0xffe5484d);
}

class RoadMateTheme {
  static ThemeData light() => _build(Brightness.light);
  static ThemeData dark() => _build(Brightness.dark);

  static ThemeData _build(Brightness brightness) {
    final dark = brightness == Brightness.dark;
    final accent = dark ? const Color(0xff72dfbb) : const Color(0xff006b53);
    final faint = dark ? const Color(0xff193e35) : const Color(0xffdcf4ea);
    final line = dark ? const Color(0xff30453e) : const Color(0xffdfe9e5);
    final ink = dark ? const Color(0xffeff8f4) : const Color(0xff122d28);
    final quiet = dark ? const Color(0xffb0c5bd) : const Color(0xff516960);
    final surface = dark ? const Color(0xff152621) : Colors.white;
    final scheme = ColorScheme.fromSeed(
      seedColor: const Color(0xff006b53),
      brightness: brightness,
      primary: accent,
      onPrimary: dark ? const Color(0xff00392c) : Colors.white,
      primaryContainer: faint,
      onPrimaryContainer: accent,
      secondaryContainer: faint,
      onSecondaryContainer: accent,
      onSurface: ink,
      onSurfaceVariant: quiet,
      surface: surface,
      outlineVariant: line,
      error: dark ? const Color(0xffffaca9) : const Color(0xffbb302e),
    );
    final base = ThemeData(colorScheme: scheme, useMaterial3: true);
    final text = base.textTheme;
    final buttonShape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(14),
    );
    final buttonType = text.labelLarge!.copyWith(
      fontWeight: FontWeight.w700,
      fontSize: 15,
      letterSpacing: 0,
    );
    OutlineInputBorder inputBorder(Color color, [double width = 1]) =>
        OutlineInputBorder(
          borderSide: BorderSide(color: color, width: width),
          borderRadius: BorderRadius.circular(14),
        );
    return base.copyWith(
      textTheme: text.copyWith(
        headlineSmall: text.headlineSmall!.copyWith(
          fontSize: 24,
          letterSpacing: -.55,
          fontWeight: FontWeight.w800,
        ),
        titleLarge: text.titleLarge!.copyWith(
          fontSize: 20,
          letterSpacing: -.3,
          fontWeight: FontWeight.w800,
        ),
        titleMedium: text.titleMedium!.copyWith(
          fontSize: 16,
          fontWeight: FontWeight.w700,
          letterSpacing: 0,
        ),
        bodyMedium: text.bodyMedium!.copyWith(height: 1.4, letterSpacing: 0),
        bodySmall: text.bodySmall!.copyWith(color: quiet, letterSpacing: .1),
      ),
      appBarTheme: AppBarThemeData(
        backgroundColor: RoadMateColors.rideHeader,
        foregroundColor: Colors.white,
        surfaceTintColor: Colors.transparent,
        centerTitle: false,
        scrolledUnderElevation: 0,
        titleTextStyle: text.titleLarge!.copyWith(
          color: Colors.white,
          fontSize: 19,
          fontWeight: FontWeight.w700,
        ),
      ),
      navigationBarTheme: NavigationBarThemeData(
        elevation: 0,
        height: 72,
        backgroundColor: surface,
        surfaceTintColor: Colors.transparent,
        indicatorColor: faint,
        iconTheme: WidgetStateProperty.resolveWith(
          (s) => IconThemeData(
            size: 23,
            color: s.contains(WidgetState.selected) ? accent : quiet,
          ),
        ),
        labelTextStyle: WidgetStateProperty.resolveWith((s) {
          final selected = s.contains(WidgetState.selected);
          return TextStyle(
            fontSize: 11,
            fontWeight: selected ? FontWeight.w800 : FontWeight.w500,
            color: selected ? accent : quiet,
          );
        }),
      ),
      navigationRailTheme: NavigationRailThemeData(
        backgroundColor: surface,
        indicatorColor: faint,
        selectedIconTheme: IconThemeData(color: accent),
        selectedLabelTextStyle: text.labelLarge!.copyWith(
          color: accent,
          fontWeight: FontWeight.w700,
        ),
      ),
      bottomSheetTheme: BottomSheetThemeData(
        backgroundColor: surface,
        surfaceTintColor: Colors.transparent,
        shape: const RoundedRectangleBorder(
          borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
        ),
      ),
      scaffoldBackgroundColor: dark
          ? const Color(0xff0c1916)
          : const Color(0xfff4f7f6),
      dialogTheme: DialogThemeData(
        backgroundColor: surface,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(22)),
      ),
      dividerTheme: DividerThemeData(color: line, thickness: 1),
      snackBarTheme: SnackBarThemeData(
        behavior: SnackBarBehavior.floating,
        shape: buttonShape,
        backgroundColor: ink,
        contentTextStyle: text.bodyMedium!.copyWith(color: surface),
        actionTextColor: faint,
      ),
      cardTheme: CardThemeData(
        elevation: 0,
        color: surface,
        margin: const EdgeInsets.symmetric(vertical: 6),
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(18),
          side: BorderSide(color: line),
        ),
      ),
      listTileTheme: ListTileThemeData(
        iconColor: quiet,
        titleTextStyle: text.titleMedium!.copyWith(
          fontSize: 15,
          fontWeight: FontWeight.w700,
          letterSpacing: 0,
          color: ink,
        ),
        subtitleTextStyle: text.bodyMedium!.copyWith(
          color: quiet,
          height: 1.42,
          fontSize: 13,
          letterSpacing: 0,
        ),
        horizontalTitleGap: 12,
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          minimumSize: const Size(0, 48),
          padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 12),
          shape: buttonShape,
          textStyle: buttonType,
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          minimumSize: const Size(0, 48),
          padding: const EdgeInsets.symmetric(horizontal: 15, vertical: 12),
          shape: buttonShape,
          textStyle: buttonType,
          side: BorderSide(color: accent.withValues(alpha: .36)),
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(
          textStyle: buttonType.copyWith(fontSize: 14),
          shape: buttonShape,
        ),
      ),
      inputDecorationTheme: InputDecorationThemeData(
        filled: true,
        fillColor: dark ? const Color(0xff10201b) : const Color(0xfffcfdfd),
        border: inputBorder(line),
        enabledBorder: inputBorder(line),
        focusedBorder: inputBorder(accent, 1.8),
        errorBorder: inputBorder(scheme.error),
        focusedErrorBorder: inputBorder(scheme.error, 1.8),
        hintStyle: text.bodyMedium!.copyWith(color: quiet),
        contentPadding: const EdgeInsets.symmetric(
          horizontal: 16,
          vertical: 15,
        ),
      ),
      chipTheme: ChipThemeData(
        selectedColor: faint,
        side: BorderSide(color: line),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
      ),
    );
  }
}
