part of '../../main.dart';

const _utilityCategories = [
  _UtilityCategory(
    type: 'gas_station',
    label: 'Trạm xăng',
    icon: Icons.local_gas_station,
    color: RoadMateColors.amber,
  ),
  _UtilityCategory(
    type: 'repair',
    label: 'Sửa xe',
    icon: Icons.build_circle_outlined,
    color: RoadMateColors.primaryDeep,
  ),
  _UtilityCategory(
    type: 'hospital',
    label: 'Bệnh viện',
    icon: Icons.local_hospital_outlined,
    color: RoadMateColors.danger,
  ),
  _UtilityCategory(
    type: 'atm',
    label: 'ATM',
    icon: Icons.atm,
    color: RoadMateColors.sky,
  ),
  _UtilityCategory(
    type: 'lodging',
    label: 'Nhà nghỉ',
    icon: Icons.hotel_outlined,
    color: RoadMateColors.violet,
  ),
  _UtilityCategory(
    type: 'food',
    label: 'Quán ăn',
    icon: Icons.restaurant_outlined,
    color: RoadMateColors.primary,
  ),
];

class UtilityPage extends StatefulWidget {
  const UtilityPage({
    required this.api,
    this.runtime,
    this.current,
    this.fromRide = false,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime? runtime;
  final LatLng? current;
  final bool fromRide;

  @override
  State<UtilityPage> createState() => _UtilityPageState();
}

class _UtilityPageState extends State<UtilityPage> {
  _UtilityCategory category = _utilityCategories.first;
  List<Map<String, dynamic>> places = [];
  LatLng? center;
  int _request = 0;
  bool loading = true;
  String? error;

  @override
  void initState() {
    super.initState();
    unawaited(_restore());
  }

  static const radii = [1, 5, 10, 20, 50];
  static const key = 'utility_radius_km';
  int radius = 5;
  int get nextRadius => radii[radii.indexOf(radius) + 1];

  Future<void> _restore() async {
    final saved = (await SharedPreferences.getInstance()).getInt(key);
    if (!mounted || _request != 0) return;
    if (saved != null && radii.contains(saved)) radius = saved;
    await _load();
  }

  Future<void> _change(int? km) async {
    if (km == null || km == radius) return;
    radius = km;
    unawaited(_load());
    final prefs = await SharedPreferences.getInstance();
    await prefs.setInt(key, radius);
  }

  Future<void> _load([_UtilityCategory? next, bool refresh = false]) async {
    final request = ++_request;
    setState(() {
      if (next != null) category = next;
      places = [];
      loading = true;
      error = null;
    });
    var locating = true;
    try {
      final fix = refresh ? null : widget.runtime?.latestPosition;
      LatLng? point = widget.current;
      if (point == null) {
        final position =
            fix != null &&
                DateTime.now().difference(fix.timestamp) <
                    const Duration(seconds: 30)
            ? fix
            : await currentPositionWithPermission();
        point = LatLng(position.latitude, position.longitude);
      }
      if (!mounted || request != _request) return;
      locating = false;
      final result = await widget.api.getNearbyPlaces(
        lat: point.latitude,
        lng: point.longitude,
        type: category.type,
        radiusMeters: radius * 1000,
      );
      if (!mounted || request != _request) return;
      setState(() {
        center = point;
        places = result
            .where(
              (place) =>
                  asDouble(place['lat']) != null &&
                  asDouble(place['lng']) != null,
            )
            .toList();
        loading = false;
      });
    } on Object catch (e) {
      if (!mounted || request != _request) return;
      setState(() {
        error = locating
            ? 'Chưa xác định được vị trí. Hãy bật GPS và cho phép truy cập vị trí.'
            : e is RoadMateApiException && !e.isNetworkError
            ? 'Dịch vụ tìm địa điểm gặp lỗi. Vui lòng thử lại sau.'
            : 'Không tải được địa điểm. Kiểm tra kết nối và thử lại.';
        loading = false;
      });
    }
  }

  Future<void> _open(Map<String, dynamic> place) async {
    final runtime = widget.runtime;
    final rideId = runtime?.activeTripId;
    final selected = await Navigator.push<bool>(
      context,
      _UtilityDetailPage.route(
        place: place,
        category: category,
        runtime: runtime,
        rideId: rideId,
      ),
    );
    if (!mounted ||
        selected != true ||
        runtime == null ||
        runtime.activeTripId != rideId) {
      return;
    }
    if (rideId != null) {
      if (widget.fromRide) {
        Navigator.pop(context);
      } else {
        Navigator.pushReplacement(
          context,
          NavigationPage.route(widget.api, runtime),
        );
      }
      return;
    }
    final saved = await Navigator.push<String>(
      context,
      MaterialPageRoute(
        builder: (_) => TripPlannerPage(
          api: widget.api,
          runtime: runtime,
          initialDestination: {
            'name': place['name'] ?? category.label,
            'lat': asDouble(place['lat']),
            'lng': asDouble(place['lng']),
          },
        ),
      ),
    );
    if (mounted && saved != null) {
      runtime.markDataChanged();
      Navigator.pop(context);
    }
  }

  Widget _results(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    if (loading) return const Center(child: CircularProgressIndicator());
    if (error != null || places.isEmpty) {
      return Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(
                error != null
                    ? Icons.cloud_off_outlined
                    : Icons.location_off_outlined,
                size: 42,
                color: colors.primary,
              ),
              const SizedBox(height: 14),
              Text(
                error ??
                    'Không tìm thấy ${category.label.toLowerCase()} trong bán kính $radius km.',
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.titleMedium,
              ),
              const SizedBox(height: 14),
              if (error == null && radius < radii.last)
                TextButton(
                  onPressed: () => _change(nextRadius),
                  child: Text('Mở rộng đến $nextRadius km'),
                ),
              FilledButton.icon(
                onPressed: _load,
                icon: const Icon(Icons.refresh),
                label: const Text('Thử lại'),
              ),
            ],
          ),
        ),
      );
    }
    final map = RoadMap(
      key: ValueKey(_request),
      current: center,
      fitPoints: places.map(_coordinate).toList(),
      extraMarkers: [
        for (final (index, place) in places.indexed)
          Marker(
            point: _coordinate(place),
            width: 44,
            height: 44,
            child: Tooltip(
              message: place['name']?.toString() ?? category.label,
              child: GestureDetector(
                onTap: () => _open(place),
                child: MapPin(
                  label: '${index + 1}',
                  color: RoadMateColors.rideHeader,
                ),
              ),
            ),
          ),
      ],
    );
    final list = Material(
      color: colors.surface,
      child: ListView.separated(
        padding: const EdgeInsets.symmetric(vertical: 6),
        itemCount: places.length + 1,
        separatorBuilder: (_, _) =>
            const Divider(height: 1, indent: 16, endIndent: 16),
        itemBuilder: (_, index) {
          if (index == 0) {
            return Padding(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
              child: Text(
                '${places.length} địa điểm trong $radius km',
                style: const TextStyle(
                  fontSize: 16,
                  fontWeight: FontWeight.w800,
                ),
              ),
            );
          }
          final place = places[index - 1];
          return ListTile(
            onTap: () => _open(place),
            leading: CircleAvatar(
              backgroundColor: RoadMateColors.rideHeader,
              foregroundColor: Colors.white,
              radius: 17,
              child: Text('$index'),
            ),
            title: Text(
              place['name']?.toString() ?? category.label,
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontWeight: FontWeight.w700),
            ),
            subtitle: Text(
              place['address']?.toString() ?? '',
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
            ),
            trailing: Text(
              formatDistance(asDouble(place['distanceM'])),
              style: TextStyle(
                color: colors.primary,
                fontWeight: FontWeight.w800,
              ),
            ),
          );
        },
      ),
    );
    return LayoutBuilder(
      builder: (_, box) => Flex(
        direction: box.maxWidth >= 620 ? Axis.horizontal : Axis.vertical,
        children: [
          Expanded(flex: 5, child: map),
          Expanded(flex: 6, child: list),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Tiện ích gần bạn'),
      actions: [
        IconButton(
          tooltip: 'Cập nhật vị trí',
          onPressed: loading ? null : () => _load(null, true),
          icon: const Icon(Icons.my_location),
        ),
      ],
    ),
    body: SafeArea(
      child: Column(
        children: [
          SizedBox(
            height: 66,
            child: ListView.separated(
              padding: const EdgeInsets.symmetric(horizontal: 12),
              scrollDirection: Axis.horizontal,
              itemCount: _utilityCategories.length,
              separatorBuilder: (_, _) => const SizedBox(width: 8),
              itemBuilder: (_, index) {
                final item = _utilityCategories[index];
                return Center(
                  child: ChoiceChip(
                    selected: category == item,
                    showCheckmark: false,
                    avatar: Icon(item.icon, size: 19),
                    label: Text(item.label),
                    onSelected: (value) {
                      if (value) unawaited(_load(item));
                    },
                  ),
                );
              },
            ),
          ),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: Row(
              children: [
                const Icon(Icons.radar, size: 20),
                const SizedBox(width: 8),
                const Expanded(child: Text('Bán kính tìm kiếm')),
                DropdownButton<int>(
                  value: radius,
                  items: [
                    for (final km in radii)
                      DropdownMenuItem(value: km, child: Text('$km km')),
                  ],
                  onChanged: _change,
                ),
              ],
            ),
          ),
          Expanded(child: _results(context)),
        ],
      ),
    ),
  );
}

class _UtilityDetailPage extends StatefulWidget {
  const _UtilityDetailPage({
    required this.place,
    required this.category,
    required this.runtime,
    required this.rideId,
  });

  final Map<String, dynamic> place;
  final _UtilityCategory category;
  final TripRuntime? runtime;
  final String? rideId;

  static Route<bool> route({
    required Map<String, dynamic> place,
    required _UtilityCategory category,
    required TripRuntime? runtime,
    required String? rideId,
  }) => MaterialPageRoute(
    builder: (_) => _UtilityDetailPage(
      place: place,
      category: category,
      runtime: runtime,
      rideId: rideId,
    ),
  );

  @override
  State<_UtilityDetailPage> createState() => _UtilityDetailPageState();
}

class _UtilityDetailPageState extends State<_UtilityDetailPage> {
  Map<String, dynamic> get place => widget.place;
  _UtilityCategory get category => widget.category;
  bool routing = false;

  Future<void> _useRoadMate() async {
    final runtime = widget.runtime!;
    if (runtime.activeTripId != widget.rideId) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Chuyến đi đã thay đổi. Hãy chọn lại địa điểm.'),
        ),
      );
      return;
    }
    if (widget.rideId == null) {
      Navigator.pop(context, true);
      return;
    }
    setState(() => routing = true);
    try {
      await runtime.addNavigationStop(
        _coordinate(place),
        isCurrent: () => mounted && ModalRoute.of(context)?.isCurrent == true,
      );
      if (mounted && ModalRoute.of(context)?.isCurrent == true) {
        Navigator.pop(context, true);
      }
    } on Object catch (e) {
      if (!mounted) return;
      setState(() => routing = false);
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            e is StateError
                ? e.message
                : 'Chưa tìm được đường. Lộ trình cũ vẫn được giữ.',
          ),
        ),
      );
    }
  }

  Future<void> _navigate(BuildContext context) async {
    final lat = asDouble(place['lat']);
    final lng = asDouble(place['lng']);
    if (lat == null || lng == null) return;
    try {
      if (await launchUrl(
        Uri.https('www.google.com', '/maps/dir/', {
          'api': '1',
          'destination': '$lat,$lng',
        }),
        mode: LaunchMode.externalApplication,
      )) {
        return;
      }
    } on Object {
      // Show the same recovery message if no maps app or browser exists.
    }
    if (context.mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Không mở được bản đồ. Hãy thử lại.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final lat = asDouble(place['lat']);
    final lng = asDouble(place['lng']);
    final point = lat == null || lng == null ? null : LatLng(lat, lng);
    final distance = asDouble(place['distanceM']);
    return Scaffold(
      appBar: AppBar(title: Text(category.label)),
      body: ListView(
        children: [
          SizedBox(
            height: 260,
            child: point == null
                ? const Center(child: Text('Không có toạ độ địa điểm'))
                : RoadMap(
                    fitPoints: [point],
                    extraMarkers: [
                      Marker(
                        point: point,
                        width: 52,
                        height: 52,
                        child: DecoratedBox(
                          decoration: BoxDecoration(
                            color: category.color,
                            shape: BoxShape.circle,
                            border: Border.all(color: Colors.white, width: 4),
                          ),
                          child: Icon(category.icon, color: Colors.white),
                        ),
                      ),
                    ],
                  ),
          ),
          Padding(
            padding: const EdgeInsets.all(20),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    CircleAvatar(
                      radius: 26,
                      backgroundColor: category.color.withValues(alpha: .14),
                      child: Icon(
                        category.icon,
                        color: category.color,
                        size: 28,
                      ),
                    ),
                    const SizedBox(width: 14),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            place['name']?.toString() ?? category.label,
                            style: const TextStyle(
                              fontSize: 22,
                              fontWeight: FontWeight.w900,
                            ),
                          ),
                          if (distance != null)
                            Text(
                              '${formatDistance(distance)} từ vị trí hiện tại',
                              style: TextStyle(
                                color: Theme.of(context)
                                    .colorScheme
                                    .onSurfaceVariant,
                              ),
                            ),
                        ],
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 18),
                Card(
                  child: ListTile(
                    leading: const Icon(Icons.place_outlined),
                    title: const Text('Địa chỉ'),
                    subtitle: Text(
                      place['address']?.toString() ?? 'Không có địa chỉ',
                    ),
                  ),
                ),
                const SizedBox(height: 16),
                if (widget.runtime != null) ...[
                  if (widget.rideId != null)
                    const Padding(
                      padding: EdgeInsets.only(bottom: 12),
                      child: Text(
                        'Chỉ cập nhật chỉ đường trên thiết bị này. Các điểm dừng còn lại và điểm đến được giữ nguyên.',
                      ),
                    ),
                  FilledButton.icon(
                    onPressed: point == null || routing ? null : _useRoadMate,
                    icon: const Icon(Icons.navigation),
                    label: Text(
                      routing
                          ? 'Đang tìm đường…'
                          : widget.rideId == null
                          ? 'Lập chuyến đến đây'
                          : 'Thêm làm điểm dừng tiếp theo',
                    ),
                    style: FilledButton.styleFrom(
                      minimumSize: const Size.fromHeight(52),
                    ),
                  ),
                  const SizedBox(height: 10),
                ],
                OutlinedButton.icon(
                  onPressed: point == null || routing
                      ? null
                      : () => _navigate(context),
                  icon: const Icon(Icons.open_in_new),
                  label: const Text('Mở Google Maps'),
                  style: OutlinedButton.styleFrom(
                    minimumSize: const Size.fromHeight(52),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _UtilityCategory {
  const _UtilityCategory({
    required this.type,
    required this.label,
    required this.icon,
    required this.color,
  });

  final String type;
  final String label;
  final IconData icon;
  final Color color;
}
