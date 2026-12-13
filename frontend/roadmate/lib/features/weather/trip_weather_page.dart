part of '../../main.dart';

/// Weather for every origin, waypoint and destination on a trip.
class TripWeatherPage extends StatefulWidget {
  const TripWeatherPage({required this.api, required this.tripId, super.key});

  final RoadMateApi api;
  final String tripId;

  @override
  State<TripWeatherPage> createState() => _TripWeatherPageState();
}

class _TripWeatherPageState extends State<TripWeatherPage> {
  Map<String, dynamic>? _weather;
  Object? _error;

  @override
  void initState() {
    super.initState();
    unawaited(_load());
  }

  Future<void> _load() async {
    setState(() {
      _weather = null;
      _error = null;
    });
    try {
      final weather = await widget.api.getTripWeather(widget.tripId);
      if (mounted) setState(() => _weather = weather);
    } on Object catch (error) {
      if (mounted) setState(() => _error = error);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Thời tiết trên tuyến')),
    body: RefreshIndicator(onRefresh: _load, child: _buildBody(context)),
  );

  Widget _buildBody(BuildContext context) {
    if (_error != null) {
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          ErrorBanner('Không tải được thời tiết: $_error'),
          const SizedBox(height: 12),
          FilledButton.icon(
            onPressed: _load,
            icon: const Icon(Icons.refresh),
            label: const Text('Thử lại'),
          ),
        ],
      );
    }
    if (_weather == null) {
      return const Center(child: CircularProgressIndicator());
    }

    final points = (_weather!['points'] as List? ?? const [])
        .whereType<Map>()
        .map((point) => Map<String, dynamic>.from(point))
        .toList();
    final failedCount = (_weather!['failedCount'] as num?)?.toInt() ?? 0;
    final warnings = points
        .expand(
          (point) =>
              ((point['weather'] as Map?)?['warnings'] as List? ?? const [])
                  .whereType<Map>(),
        )
        .toList();

    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 24),
      children: [
        _WeatherOverview(warnings: warnings),
        if (failedCount > 0)
          Padding(
            padding: const EdgeInsets.only(top: 10),
            child: Text(
              'Không lấy được thời tiết tại $failedCount điểm.',
              style: const TextStyle(color: RoadMateColors.muted),
            ),
          ),
        if (points.isEmpty)
          const Padding(
            padding: EdgeInsets.only(top: 24),
            child: ErrorBanner('Chuyến đi chưa có điểm để xem thời tiết.'),
          ),
        for (final point in points) _WeatherPointCard(point: point),
      ],
    );
  }
}

class _WeatherOverview extends StatelessWidget {
  const _WeatherOverview({required this.warnings});

  final List<Map> warnings;

  @override
  Widget build(BuildContext context) {
    final hasWarning = warnings.isNotEmpty;
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: hasWarning
            ? RoadMateColors.coral.withValues(alpha: 0.12)
            : RoadMateColors.primarySoft,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(
          color: hasWarning
              ? RoadMateColors.coral.withValues(alpha: 0.45)
              : RoadMateColors.primary.withValues(alpha: 0.35),
        ),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(
            hasWarning
                ? Icons.warning_amber_rounded
                : Icons.cloud_done_outlined,
            color: hasWarning
                ? RoadMateColors.coral
                : RoadMateColors.primaryDeep,
            size: 30,
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  hasWarning
                      ? 'Có cảnh báo thời tiết trên tuyến'
                      : 'Không có cảnh báo mưa/gió',
                  style: const TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                  ),
                ),
                const SizedBox(height: 4),
                Text(
                  hasWarning
                      ? 'Kiểm tra các điểm được đánh dấu phía dưới trước khi tiếp tục.'
                      : 'Thời tiết hiện tại không có mưa to hoặc gió mạnh được dự báo.',
                  style: const TextStyle(color: RoadMateColors.muted),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _WeatherPointCard extends StatelessWidget {
  const _WeatherPointCard({required this.point});

  final Map<String, dynamic> point;

  @override
  Widget build(BuildContext context) {
    final weather = Map<String, dynamic>.from(point['weather'] as Map);
    final current = Map<String, dynamic>.from(weather['current'] as Map);
    final warnings = (weather['warnings'] as List? ?? const [])
        .whereType<Map>()
        .map((warning) => Map<String, dynamic>.from(warning))
        .toList();
    final hourly = (weather['hourly'] as List? ?? const [])
        .whereType<Map>()
        .map((hour) => Map<String, dynamic>.from(hour))
        .take(4)
        .toList();
    final kind = point['kind']?.toString() ?? 'waypoint';

    return Card(
      margin: const EdgeInsets.only(top: 12),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  radius: 17,
                  backgroundColor: _kindColor(kind).withValues(alpha: 0.14),
                  child: Icon(
                    _kindIcon(kind),
                    color: _kindColor(kind),
                    size: 20,
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        _kindLabel(kind),
                        style: const TextStyle(
                          color: RoadMateColors.muted,
                          fontSize: 12,
                        ),
                      ),
                      Text(
                        point['name']?.toString() ?? 'Điểm trên tuyến',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(
                          fontSize: 17,
                          fontWeight: FontWeight.w800,
                        ),
                      ),
                    ],
                  ),
                ),
                Text(
                  '${(asDouble(current['temperatureC']) ?? 0).round()}°',
                  style: const TextStyle(
                    fontSize: 34,
                    fontWeight: FontWeight.w900,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 10),
            Text(
              current['description']?.toString() ?? 'Đang cập nhật',
              style: const TextStyle(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: _WeatherMetric(
                    icon: Icons.water_drop_outlined,
                    label: 'Mưa',
                    value:
                        '${(asDouble(current['precipitationMm']) ?? 0).toStringAsFixed(1)} mm',
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: _WeatherMetric(
                    icon: Icons.air,
                    label: 'Gió',
                    value:
                        '${(asDouble(current['windKmh']) ?? 0).round()} km/h',
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: _WeatherMetric(
                    icon: Icons.speed,
                    label: 'Giật',
                    value:
                        '${(asDouble(current['gustKmh']) ?? 0).round()} km/h',
                  ),
                ),
              ],
            ),
            if (warnings.isNotEmpty) ...[
              const SizedBox(height: 12),
              for (final warning in warnings)
                Container(
                  width: double.infinity,
                  margin: const EdgeInsets.only(top: 6),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: RoadMateColors.coral.withValues(alpha: 0.11),
                    borderRadius: BorderRadius.circular(12),
                  ),
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Icon(
                        Icons.warning_amber_rounded,
                        color: RoadMateColors.coral,
                        size: 20,
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          warning['message']?.toString() ??
                              'Có cảnh báo thời tiết',
                          style: const TextStyle(
                            color: RoadMateColors.danger,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
            ],
            if (hourly.isNotEmpty) ...[
              const SizedBox(height: 14),
              const Text(
                'Dự báo giờ tới',
                style: TextStyle(
                  color: RoadMateColors.muted,
                  fontWeight: FontWeight.w700,
                ),
              ),
              const SizedBox(height: 8),
              Row(
                children: [
                  for (final hour in hourly)
                    Expanded(child: _HourlyWeather(hour: hour)),
                ],
              ),
            ],
          ],
        ),
      ),
    );
  }

  static IconData _kindIcon(String kind) => switch (kind) {
    'origin' => Icons.trip_origin,
    'destination' => Icons.flag_outlined,
    _ => Icons.place_outlined,
  };

  static Color _kindColor(String kind) => switch (kind) {
    'origin' => RoadMateColors.primaryDeep,
    'destination' => RoadMateColors.coral,
    _ => RoadMateColors.violet,
  };

  static String _kindLabel(String kind) => switch (kind) {
    'origin' => 'Điểm đi',
    'destination' => 'Điểm đến',
    _ => 'Điểm dừng',
  };
}

class _WeatherMetric extends StatelessWidget {
  const _WeatherMetric({
    required this.icon,
    required this.label,
    required this.value,
  });

  final IconData icon;
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 10),
    decoration: BoxDecoration(
      color: RoadMateColors.surface,
      borderRadius: BorderRadius.circular(12),
    ),
    child: Column(
      children: [
        Icon(icon, size: 18, color: RoadMateColors.muted),
        const SizedBox(height: 4),
        Text(
          value,
          style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 12),
        ),
        Text(
          label,
          style: const TextStyle(color: RoadMateColors.muted, fontSize: 11),
        ),
      ],
    ),
  );
}

class _HourlyWeather extends StatelessWidget {
  const _HourlyWeather({required this.hour});

  final Map<String, dynamic> hour;

  @override
  Widget build(BuildContext context) {
    final parsed = DateTime.tryParse(hour['time']?.toString() ?? '');
    final label = parsed == null
        ? '--:--'
        : '${parsed.hour.toString().padLeft(2, '0')}:00';
    final rain = asDouble(hour['precipitationMm']) ?? 0;
    return Column(
      children: [
        Text(
          label,
          style: const TextStyle(color: RoadMateColors.muted, fontSize: 11),
        ),
        const SizedBox(height: 3),
        Icon(
          rain >= 2 ? Icons.grain : Icons.wb_sunny_outlined,
          size: 19,
          color: rain >= 2 ? RoadMateColors.sky : RoadMateColors.amber,
        ),
        const SizedBox(height: 3),
        Text(
          '${(asDouble(hour['temperatureC']) ?? 0).round()}°',
          style: const TextStyle(fontWeight: FontWeight.w800),
        ),
        Text(
          '${rain.toStringAsFixed(1)}mm',
          style: const TextStyle(color: RoadMateColors.muted, fontSize: 10),
        ),
      ],
    );
  }
}
