part of '../main.dart';

class StatCard extends StatelessWidget {
  const StatCard({
    required this.label,
    required this.value,
    required this.icon,
    super.key,
  });
  final String label;
  final String value;
  final IconData icon;

  @override
  Widget build(BuildContext context) => Card(
    child: Padding(
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(icon, color: Theme.of(context).colorScheme.primary),
          const SizedBox(height: 8),
          Text(
            label,
            style: TextStyle(
              color: Theme.of(context).colorScheme.onSurfaceVariant,
            ),
          ),
          Text(value, style: const TextStyle(fontWeight: FontWeight.bold)),
        ],
      ),
    ),
  );
}

class ChecklistItem extends StatelessWidget {
  const ChecklistItem({required this.text, super.key});
  final String text;

  @override
  Widget build(BuildContext context) => ListTile(
    contentPadding: EdgeInsets.zero,
    leading: const Icon(Icons.check_circle_outline),
    title: Text(text),
  );
}

class EmptyState extends StatelessWidget {
  const EmptyState({
    required this.text,
    this.icon = Icons.explore_outlined,
    super.key,
  });
  final String text;
  final IconData icon;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 25, horizontal: 20),
    child: Column(
      children: [
        _IconTile(icon, size: 46),
        const SizedBox(height: 12),
        ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 340),
          child: Text(
            text,
            textAlign: TextAlign.center,
            style: TextStyle(
              color: Theme.of(context).colorScheme.onSurfaceVariant,
            ),
          ),
        ),
      ],
    ),
  );
}

class ErrorBanner extends StatelessWidget {
  const ErrorBanner(this.message, {super.key});
  final String message;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return Container(
      margin: const EdgeInsets.symmetric(vertical: 6),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: colors.errorContainer,
        borderRadius: BorderRadius.circular(14),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(Icons.error_outline, color: colors.onErrorContainer, size: 21),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              message,
              style: TextStyle(color: colors.onErrorContainer),
            ),
          ),
        ],
      ),
    );
  }
}

class SectionLabel extends StatelessWidget {
  const SectionLabel(this.text, {super.key});
  final String text;
  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(2, 18, 2, 8),
    child: Text(
      text.toUpperCase(),
      style: TextStyle(
        fontSize: 12,
        fontWeight: FontWeight.w800,
        letterSpacing: 1.05,
        color: Theme.of(context).colorScheme.onSurfaceVariant,
      ),
    ),
  );
}

class InitialAvatar extends StatelessWidget {
  const InitialAvatar(this.name, {this.radius = 20, this.color, super.key});
  final String? name;
  final double radius;
  final Color? color;

  static String initials(String? name) {
    final parts = (name ?? '').trim().split(RegExp(r'\s+'))
      ..removeWhere((part) => part.isEmpty);
    if (parts.isEmpty) return '?';
    if (parts.length == 1) return parts.first.characters.first.toUpperCase();
    return (parts[parts.length - 2].characters.first +
            parts.last.characters.first)
        .toUpperCase();
  }

  @override
  Widget build(BuildContext context) => CircleAvatar(
    radius: radius,
    backgroundColor: color ?? Theme.of(context).colorScheme.primaryContainer,
    child: Text(
      initials(name),
      style: TextStyle(
        color: color == null
            ? Theme.of(context).colorScheme.primary
            : RoadMateColors.primaryDeep,
        fontWeight: FontWeight.w800,
        fontSize: radius * 0.7,
      ),
    ),
  );
}

/// Value + caption tile used by the stats grids.
class MetricTile extends StatelessWidget {
  const MetricTile({
    required this.value,
    required this.label,
    this.inverted = false,
    super.key,
  });
  final String value;
  final String label;
  final bool inverted;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 10),
    decoration: BoxDecoration(
      color: inverted
          ? Colors.white.withValues(alpha: 0.08)
          : Theme.of(context).colorScheme.surface,
      borderRadius: BorderRadius.circular(14),
    ),
    child: Column(
      children: [
        FittedBox(
          child: Text(
            value,
            style: TextStyle(
              fontSize: 18,
              fontWeight: FontWeight.w800,
              color: inverted ? Colors.white : null,
            ),
          ),
        ),
        const SizedBox(height: 2),
        Text(
          label,
          textAlign: TextAlign.center,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: TextStyle(
            fontSize: 12,
            color: inverted
                ? Colors.white70
                : Theme.of(context).colorScheme.onSurfaceVariant,
          ),
        ),
      ],
    ),
  );
}

class MapPin extends StatelessWidget {
  const MapPin({required this.label, required this.color, super.key});
  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    alignment: Alignment.center,
    decoration: BoxDecoration(
      color: color,
      shape: BoxShape.circle,
      border: Border.all(color: Colors.white, width: 3),
      boxShadow: const [BoxShadow(blurRadius: 6, color: Colors.black26)],
    ),
    child: Text(
      label,
      style: const TextStyle(
        color: Colors.white,
        fontWeight: FontWeight.w800,
        fontSize: 12,
      ),
    ),
  );
}

/// OpenStreetMap-based map (no API key needed) with the planned route,
/// optional traveled track, stop pins and the rider position.
class RoadMap extends StatelessWidget {
  const RoadMap({
    this.controller,
    this.options,
    this.waitingForOrigin = false,
    this.tileStatusTop = 10,
    this.route = const [],
    this.traveled = const [],
    this.stops = const [],
    this.current,
    this.heading,
    this.extraMarkers = const [],
    this.fitPoints = const [],
    this.interactive = true,
    this.initialZoom = 13,
    this.accuracy,
    super.key,
  });

  final MapController? controller;

  /// Interactive viewers can own the camera instead of fitting every point.
  final MapOptions? options;
  final bool waitingForOrigin;
  final double tileStatusTop;
  final List<LatLng> route;
  final List<LatLng> traveled;

  /// Origin, waypoints, destination in order.
  final List<LatLng> stops;
  final LatLng? current;
  final double? heading;
  final List<Marker> extraMarkers;
  final List<LatLng> fitPoints;
  final bool interactive;
  final double initialZoom;
  final double? accuracy;

  MapOptions _defaultOptions() {
    final points = [...route, ...stops, ...fitPoints, ?current];
    final fit = points.length >= 2
        ? CameraFit.coordinates(
            coordinates: points,
            padding: const EdgeInsets.all(48),
            maxZoom: 16,
          )
        : null;
    return MapOptions(
      initialCenter: points.isEmpty ? defaultMapCenter : points.first,
      initialZoom: initialZoom,
      initialCameraFit: fit,
      interactionOptions: InteractionOptions(
        flags: interactive ? InteractiveFlag.all : InteractiveFlag.none,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return FlutterMap(
      mapController: controller,
      options: options ?? _defaultOptions(),
      children: [
        _MapSurface(
          waitingForOrigin: waitingForOrigin,
          statusPadding: EdgeInsets.fromLTRB(10, tileStatusTop, 66, 0),
        ),
        if (current != null &&
            accuracy != null &&
            accuracy!.isFinite &&
            accuracy! > 0)
          CircleLayer(
            circles: [
              CircleMarker(
                point: current!,
                radius: accuracy!,
                useRadiusInMeter: true,
                color: const Color(0x301261ed),
              ),
            ],
          ),
        PolylineLayer(
          polylines: [
            if (route.length >= 2)
              Polyline(
                points: route,
                strokeWidth: 6,
                color: const Color(0xff1867f6),
                borderStrokeWidth: 2,
                borderColor: Colors.white,
              ),
            if (traveled.length >= 2)
              Polyline(
                points: traveled,
                strokeWidth: 5,
                color: RoadMateColors.violet,
              ),
          ],
        ),
        MarkerLayer(
          markers: [
            for (var i = 0; i < stops.length; i++)
              Marker(
                point: stops[i],
                width: 30,
                height: 30,
                child: MapPin(
                  label: i == 0
                      ? 'A'
                      : i == stops.length - 1
                      ? 'B'
                      : '$i',
                  color: i == 0
                      ? RoadMateColors.primaryDeep
                      : i == stops.length - 1
                      ? RoadMateColors.coral
                      : RoadMateColors.violet,
                ),
              ),
            ...extraMarkers,
            if (current != null)
              Marker(
                point: current!,
                width: accuracy == null ? 44 : 20,
                height: accuracy == null ? 44 : 20,
                child: Transform.rotate(
                  angle: (heading ?? 0) * math.pi / 180,
                  child: Container(
                    decoration: BoxDecoration(
                      color: const Color(0xff1261ed),
                      shape: BoxShape.circle,
                      border: Border.all(color: Colors.white, width: 3),
                      boxShadow: const [
                        BoxShadow(blurRadius: 8, color: Colors.black26),
                      ],
                    ),
                    child: accuracy != null
                        ? null
                        : const Icon(
                            Icons.navigation,
                            color: Colors.white,
                            size: 22,
                          ),
                  ),
                ),
              ),
          ],
        ),
        const _MapCredit(),
      ],
    );
  }
}

/// Press and hold for [holdDuration] to trigger (avoids accidental SOS).
class SosHoldButton extends StatefulWidget {
  const SosHoldButton({
    required this.onTriggered,
    this.size = 72,
    this.holdDuration = const Duration(seconds: 3),
    this.onProgress,
    super.key,
  });
  final VoidCallback onTriggered;
  final double size;
  final Duration holdDuration;
  final ValueChanged<double>? onProgress;

  @override
  State<SosHoldButton> createState() => _SosHoldButtonState();
}

class _SosHoldButtonState extends State<SosHoldButton>
    with SingleTickerProviderStateMixin {
  late final AnimationController _hold = AnimationController(
    vsync: this,
    duration: widget.holdDuration,
  );

  @override
  void initState() {
    super.initState();
    _hold.addListener(() => widget.onProgress?.call(_hold.value));
    _hold.addStatusListener((status) {
      if (status == AnimationStatus.completed) {
        HapticFeedback.heavyImpact();
        widget.onTriggered();
        _hold.reset();
      }
    });
  }

  @override
  void dispose() {
    _hold.dispose();
    super.dispose();
  }

  void _cancel() {
    if (_hold.status != AnimationStatus.completed) _hold.reverse();
  }

  @override
  Widget build(BuildContext context) => Semantics(
    button: true,
    label: 'SOS, giữ ${widget.holdDuration.inSeconds} giây để gửi',
    child: GestureDetector(
      onTapDown: (_) {
        HapticFeedback.mediumImpact();
        _hold.forward();
      },
      onTapUp: (_) => _cancel(),
      onTapCancel: _cancel,
      child: AnimatedBuilder(
        animation: _hold,
        builder: (context, _) => SizedBox(
          width: widget.size,
          height: widget.size,
          child: Stack(
            alignment: Alignment.center,
            children: [
              Container(
                decoration: const BoxDecoration(
                  color: RoadMateColors.danger,
                  shape: BoxShape.circle,
                  boxShadow: [
                    BoxShadow(blurRadius: 12, color: Color(0x55e5484d)),
                  ],
                ),
              ),
              SizedBox.expand(
                child: CircularProgressIndicator(
                  value: _hold.value,
                  strokeWidth: 5,
                  color: Colors.white,
                  backgroundColor: Colors.white24,
                ),
              ),
              Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(
                    'SOS',
                    style: TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w900,
                      fontSize: widget.size * 0.24,
                    ),
                  ),
                  Text(
                    'giữ ${widget.holdDuration.inSeconds}s',
                    style: TextStyle(
                      color: Colors.white70,
                      fontSize: widget.size * 0.13,
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    ),
  );
}

/// A bottom-navigation tab that reloads its data when the shell asks:
/// when the tab is opened again and after a trip starts or finishes.
mixin RefreshableTab<T extends StatefulWidget> on State<T> {
  ValueListenable<int>? get refreshSignal;

  void reload();

  void _onRefresh() {
    if (mounted) reload();
  }

  @override
  void initState() {
    super.initState();
    refreshSignal?.addListener(_onRefresh);
  }

  @override
  void dispose() {
    refreshSignal?.removeListener(_onRefresh);
    super.dispose();
  }
}

class _MapCredit extends StatelessWidget {
  const _MapCredit();

  @override
  Widget build(BuildContext context) => Align(
    alignment: Alignment.bottomRight,
    child: Material(
      color: Colors.white,
      child: InkWell(
        onTap: () =>
            launchUrl(Uri.https('www.openstreetmap.org', '/copyright')),
        child: const Padding(
          padding: EdgeInsets.symmetric(horizontal: 6, vertical: 2),
          child: Text(
            '© OpenStreetMap contributors',
            style: TextStyle(
              fontSize: 11,
              color: Color(0xff11466e),
              decoration: TextDecoration.underline,
            ),
          ),
        ),
      ),
    ),
  );
}
