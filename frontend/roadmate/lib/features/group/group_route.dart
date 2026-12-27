part of '../../main.dart';

/// Private groups have no waypoint collection. Use a readable itinerary in
/// the optional description of new rooms, leaving existing descriptions alone.
String? groupItinerary(List<Map<String, dynamic>> stops) {
  if (stops.isEmpty) return null;
  return [
    'Điểm dừng của đoàn',
    for (final stop in stops)
      '• ${(stop['name'] as String? ?? 'Điểm dừng').replaceAll(RegExp(r'\s+'), ' ').characters.take(65)} (${asDouble(stop['lat'])!.toStringAsFixed(6)}, ${asDouble(stop['lng'])!.toStringAsFixed(6)})',
  ].join('\n');
}

List<Map<String, dynamic>> _readStops(String? description) {
  final lines = description?.split('\n\n').first.split('\n');
  if (lines == null ||
      lines.first != 'Điểm dừng của đoàn' ||
      lines.length > 9) {
    return [];
  }
  final pattern = RegExp(r'^• (.+) \((-?\d+\.\d{6}), (-?\d+\.\d{6})\)$');
  final stops = <Map<String, dynamic>>[];
  for (final line in lines.skip(1)) {
    final match = pattern.firstMatch(line);
    if (match == null) return [];
    final lat = double.parse(match[2]!);
    final lng = double.parse(match[3]!);
    if (lat.abs() > 90 || lng.abs() > 180) return [];
    stops.add({'name': match[1], 'lat': lat, 'lng': lng, 'plannedStayMin': 30});
  }
  return stops;
}

Map<String, dynamic>? _groupPlace(Map<String, dynamic> group, String prefix) {
  final lat = asDouble(group['${prefix}Lat']);
  final lng = asDouble(group['${prefix}Lng']);
  if (lat == null || lng == null) return null;
  return {'name': group['${prefix}Name'], 'lat': lat, 'lng': lng};
}

class GroupRoutePlan {
  GroupRoutePlan(this.origin, this.stops, this.destination);
  final Map<String, dynamic> origin, destination;
  final List<Map<String, dynamic>> stops;

  static GroupRoutePlan? fromGroup(Map<String, dynamic> group) {
    final meeting =
        group['meeting'] as Map<String, dynamic>? ??
        _groupPlace(group, 'origin');
    final dest = _groupPlace(group, 'dest');
    if (meeting == null || dest == null) return null;
    return GroupRoutePlan(
      meeting,
      _readStops(group['description'] as String?),
      dest,
    );
  }

  List<LatLng> get points => [
    for (final place in [origin, ...stops, destination])
      LatLng(asDouble(place['lat'])!, asDouble(place['lng'])!),
  ];

  String get signature => jsonEncode([origin, stops, destination]);

  Future<TripDraft> calculate(RoadMateApi api) async {
    final route = await api.getDirections(
      originLat: asDouble(origin['lat'])!,
      originLng: asDouble(origin['lng'])!,
      destinationLat: asDouble(destination['lat'])!,
      destinationLng: asDouble(destination['lng'])!,
      waypoints: [
        for (final stop in stops)
          {'lat': asDouble(stop['lat'])!, 'lng': asDouble(stop['lng'])!},
      ],
    );
    return TripDraft(
      origin: origin,
      destination: destination,
      waypoints: stops,
      route: route,
      avoidHighway: false,
      avoidToll: false,
    );
  }
}

class _GroupRoutePreview extends StatefulWidget {
  _GroupRoutePreview(this.api, this.plan)
    : super(key: ValueKey(plan.signature));
  final RoadMateApi api;
  final GroupRoutePlan plan;

  @override
  State<_GroupRoutePreview> createState() => _GroupRoutePreviewState();
}

class _GroupRoutePreviewState extends State<_GroupRoutePreview> {
  late Future<TripDraft> preview = widget.plan.calculate(widget.api);

  @override
  Widget build(BuildContext context) => FutureBuilder<TripDraft>(
    future: preview,
    builder: (context, snapshot) {
      final route = snapshot.data?.route;
      if (snapshot.hasError) {
        return TextButton.icon(
          onPressed: () =>
              setState(() => preview = widget.plan.calculate(widget.api)),
          icon: const Icon(Icons.refresh),
          label: const Text('Thử lại xem trước lộ trình'),
        );
      }
      if (route == null) return const LinearProgressIndicator();
      return Column(
        children: [
          SizedBox(
            height: 180,
            child: ClipRRect(
              borderRadius: BorderRadius.circular(14),
              child: RoadMap(
                route: decodePolyline(route['polyline'] as String?),
                stops: widget.plan.points,
                interactive: false,
              ),
            ),
          ),
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 10),
            child: Text(
              _routeSummary(route),
              style: const TextStyle(fontWeight: FontWeight.bold),
            ),
          ),
        ],
      );
    },
  );
}

String _routeSummary(Map<String, dynamic> route) =>
    '${formatKm(asDouble(route['distanceKm']))} · ${formatMinutes(route['etaMinutes'] as num?)}';
