export type UserRole = 'user' | 'admin';

export interface PagedAdminResponse<T> {
  items: T[];
  total: number;
  page: number;
  perPage: number;
}

export interface UserProfileResponse {
  id: string;
  name: string;
  email: string | null;
  phone: string | null;
  avatarUrl: string | null;
  role: UserRole;
  isBanned: boolean;
}

export interface AdminOverviewCounts {
  totalUsers: number;
  activeUsers: number;
  bannedUsers: number;
  adminUsers: number;
  totalTrips: number;
  activeTrips: number;
  publicTrips: number;
  totalGroups: number;
  openGroups: number;
  publicGroups: number;
  totalAlerts: number;
  openAlerts: number;
  criticalOpenAlerts: number;
  totalComments: number;
}

export interface AdminDailyActivityPoint {
  date: string;
  newUsers: number;
  tripsCreated: number;
  alertsRaised: number;
}

export interface AdminDashboardResponse {
  counts: AdminOverviewCounts;
  last7Days: AdminDailyActivityPoint[];
  openAlerts: AdminAlertSummary[];
  recentAuditLogs: AdminAuditLogSummary[];
}

export interface AdminUserSummary {
  id: string;
  firebaseUid: string;
  name: string;
  email: string | null;
  phone: string | null;
  role: UserRole;
  isBanned: boolean;
  bannedAt: string | null;
  banReason: string | null;
  isDeleted: boolean;
  createdAt: string;
  updatedAt: string | null;
}

export interface AdminUserDetail extends AdminUserSummary {
  avatarUrl: string | null;
  vehicleType: string | null;
  plateNumber: string | null;
  bannedBy: string | null;
  tripCount: number;
  groupCount: number;
  alertCount: number;
  commentCount: number;
}

export interface AdminTripSummary {
  id: string;
  ownerId: string;
  ownerName: string;
  ownerEmail: string | null;
  title: string;
  status: string;
  visibility: string;
  originName: string;
  destName: string;
  distanceKm: number;
  likeCount: number;
  commentCount: number;
  isDeleted: boolean;
  startTime: string | null;
  endTime: string | null;
  createdAt: string;
}

export interface AdminGroupSummary {
  id: string;
  leaderId: string;
  leaderName: string;
  name: string;
  code: string;
  status: string;
  visibility: string;
  memberCount: number;
  maxMembers: number;
  originName: string | null;
  destName: string | null;
  isDeleted: boolean;
  departAt: string | null;
  createdAt: string;
}

export interface AdminAlertSummary {
  id: string;
  tripId: string;
  tripTitle: string;
  userId: string;
  userName: string;
  userPhone: string | null;
  type: string;
  status: string;
  lat: number;
  lng: number;
  battery: number | null;
  repeatCount: number;
  resolvedBy: string | null;
  resolvedAt: string | null;
  simulation: string | null;
  createdAt: string;
}

export interface AdminCommentSummary {
  id: string;
  tripId: string;
  tripTitle: string;
  authorId: string;
  authorName: string;
  parentCommentId: string | null;
  content: string;
  isDeleted: boolean;
  createdAt: string;
}

export interface AdminAuditLogSummary {
  id: string;
  actorUserId: string;
  actorName: string | null;
  actorEmail: string | null;
  action: string;
  targetType: string;
  targetId: string | null;
  summary: string;
  metadataJson: string | null;
  createdAt: string;
}

export interface AdminSession {
  mode: 'dev' | 'firebase';
  userId: string;
  firebaseUid: string;
  name: string;
  email: string | null;
  avatarUrl: string | null;
  role: UserRole;
  devUid?: string;
  devEmail?: string;
  devRole?: string;
  idToken?: string;
}
