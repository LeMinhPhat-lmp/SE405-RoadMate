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
  const UtilityPage({required this.api, this.current, super.key});

  final RoadMateApi api;
  final LatLng? current;

  static Route<void> route(RoadMateApi api, LatLng? current) =>
      MaterialPageRoute(
        builder: (_) => UtilityPage(api: api, current: current),
      );

  @override
  State<UtilityPage> createState() => _UtilityPageState();
}

class _UtilityPageState extends State<UtilityPage> {
  final mapController = MapController();
  _UtilityCategory category = _utilityCategories.first;
  List<Map<String, dynamic>> places = [];
  bool loading = true;
  Object? error;

  LatLng get center => widget.current ?? defaultMapCenter;

  @override
  void initState() {
    super.initState();
    unawaited(_load());
  }

  Future<void> _load() async {
    setState(() {
      loading = true;
      error = null;
    });
    try {
      final result = await widget.api.getNearbyPlaces(
        lat: center.latitude,
        lng: center.longitude,
        type: category.type,
      );
      if (!mounted) return;
      setState(() {
        places = result;
        loading = false;
      });
    } on Object catch (exception) {
      if (!mounted) return;
      setState(() {
        error = exception;
        loading = false;
      });
    }
  }

  void _select(_UtilityCategory next) {
    if (category.type == next.type) return;
    setState(() => category = next);
    unawaited(_load());
  }

  void _open(Map<String, dynamic> place) {
    Navigator.of(context)
        .push(_UtilityDetailPage.route(place: place, category: category));
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Tìm tiện ích dọc đường'),
      actions: [
        IconButton(
          tooltip: 'Tải lại',
          onPressed: loading ? null : _load,
          icon: const Icon(Icons.refresh),
        ),
      ],
    ),
    body: Column(
      children: [
        SizedBox(
          height: 94,
          child: ListView.separated(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 12),
            scrollDirection: Axis.horizontal,
            itemCount: _utilityCategories.length,
            separatorBuilder: (_, _) => const SizedBox(width: 8),
            itemBuilder: (_, index) {
              final item = _utilityCategories[index];
              final selected = item.type == category.type;
              return ChoiceChip(
                selected: selected,
                avatar: Icon(item.icon, color: item.color, size: 20),
                label: Text(item.label),
                onSelected: (_) => _select(item),
              );
            },
          ),
        ),
        Expanded(
          child: Stack(
            children: [
              RoadMap(
                controller: mapController,
                current: center,
                extraMarkers: [
                  for (final place in places)
                    Marker(
                      point: LatLng(
                        asDouble(place['lat'])!,
                        asDouble(place['lng'])!,
                      ),
                      width: 42,
                      height: 42,
                      child: GestureDetector(
                        onTap: () => _open(place),
                        child: DecoratedBox(
                          decoration: BoxDecoration(
                            color: category.color,
                            shape: BoxShape.circle,
                            border: Border.all(color: Colors.white, width: 3),
                          ),
                          child: Icon(category.icon, color: Colors.white),
                        ),
                      ),
                    ),
                ],
              ),
              if (loading) const Center(child: CircularProgressIndicator()),
              if (error != null && !loading)
                Center(
                  child: Card(
                    margin: const EdgeInsets.all(24),
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          const Icon(Icons.cloud_off_outlined),
                          const SizedBox(height: 8),
                          Text(
                            'Không tải được tiện ích: $error',
                            textAlign: TextAlign.center,
                          ),
                          TextButton(
                            onPressed: _load,
                            child: const Text('Thử lại'),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              Align(
                alignment: Alignment.bottomCenter,
                child: Container(
                  constraints: const BoxConstraints(maxHeight: 310),
                  decoration: const BoxDecoration(
                    color: Colors.white,
                    borderRadius: BorderRadius.vertical(
                      top: Radius.circular(24),
                    ),
                  ),
                  child: _PlaceList(
                    category: category,
                    places: places,
                    loading: loading,
                    onOpen: _open,
                  ),
                ),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

class _PlaceList extends StatelessWidget {
  const _PlaceList({
    required this.category,
    required this.places,
    required this.loading,
    required this.onOpen,
  });

  final _UtilityCategory category;
  final List<Map<String, dynamic>> places;
  final bool loading;
  final void Function(Map<String, dynamic>) onOpen;

  @override
  Widget build(BuildContext context) => Column(
    mainAxisSize: MainAxisSize.min,
    children: [
      Container(
        width: 42,
        height: 4,
        margin: const EdgeInsets.only(top: 10),
        decoration: BoxDecoration(
          color: RoadMateColors.muted,
          borderRadius: BorderRadius.circular(99),
        ),
      ),
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 10, 16, 6),
        child: Row(
          children: [
            Text(
              category.label,
              style: const TextStyle(fontWeight: FontWeight.w900, fontSize: 18),
            ),
            const Spacer(),
            Text(
              loading ? 'Đang tìm…' : '${places.length} địa điểm',
              style: const TextStyle(color: RoadMateColors.muted),
            ),
          ],
        ),
      ),
      Flexible(
        child: places.isEmpty && !loading
            ? const Padding(
                padding: EdgeInsets.all(24),
                child: Text('Không tìm thấy địa điểm phù hợp trong 5 km.'),
              )
            : ListView.separated(
                shrinkWrap: true,
                padding: const EdgeInsets.fromLTRB(12, 0, 12, 16),
                itemCount: places.length,
                separatorBuilder: (_, _) => const Divider(height: 1),
                itemBuilder: (_, index) {
                  final place = places[index];
                  final distance = asDouble(place['distanceM']);
                  return ListTile(
                    leading: CircleAvatar(
                      backgroundColor: category.color.withValues(alpha: .13),
                      child: Icon(category.icon, color: category.color),
                    ),
                    title: Text(
                      place['name']?.toString() ?? category.label,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(fontWeight: FontWeight.w800),
                    ),
                    subtitle: Text(
                      place['address']?.toString() ?? '',
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    trailing: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.end,
                      children: [
                        const Icon(
                          Icons.navigation,
                          color: RoadMateColors.primary,
                        ),
                        if (distance != null)
                          Text(
                            formatDistance(distance),
                            style: const TextStyle(fontSize: 12),
                          ),
                      ],
                    ),
                    onTap: () => onOpen(place),
                  );
                },
              ),
      ),
    ],
  );
}

class _UtilityDetailPage extends StatelessWidget {
  const _UtilityDetailPage({required this.place, required this.category});

  final Map<String, dynamic> place;
  final _UtilityCategory category;

  static Route<void> route({
    required Map<String, dynamic> place,
    required _UtilityCategory category,
  }) => MaterialPageRoute(
    builder: (_) => _UtilityDetailPage(place: place, category: category),
  );

  Future<void> _navigate() async {
    final lat = asDouble(place['lat']);
    final lng = asDouble(place['lng']);
    if (lat == null || lng == null) return;
    await launchUrl(
      Uri.parse(googleMapsLink(lat, lng)),
      mode: LaunchMode.externalApplication,
    );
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
                    current: point,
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
                              style: const TextStyle(
                                color: RoadMateColors.muted,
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
                FilledButton.icon(
                  onPressed: point == null ? null : _navigate,
                  icon: const Icon(Icons.navigation),
                  label: const Text('Dẫn đường'),
                  style: FilledButton.styleFrom(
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
