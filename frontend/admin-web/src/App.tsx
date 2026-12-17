import { Admin, Resource } from 'react-admin';
import PeopleIcon from '@mui/icons-material/People';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import RouteIcon from '@mui/icons-material/Route';
import GroupsIcon from '@mui/icons-material/Groups';
import CommentIcon from '@mui/icons-material/Comment';
import HistoryIcon from '@mui/icons-material/History';
import { authProvider } from './providers/authProvider';
import { dataProvider } from './providers/dataProvider';
import { AdminLayout } from './components/AdminLayout';
import { LoginPage } from './components/LoginPage';
import { Dashboard } from './pages/Dashboard';
import { UserList, UserShow } from './resources/users';
import { AlertList, AlertShow } from './resources/alerts';
import { TripList, TripShow } from './resources/trips';
import { GroupList, GroupShow } from './resources/groups';
import { CommentList } from './resources/comments';
import { AuditLogList, AuditLogShow } from './resources/auditLogs';
import { roadmateDarkTheme, roadmateLightTheme } from './theme/roadmateTheme';

export function App() {
  return (
    <Admin
      title="RoadMate Admin"
      dataProvider={dataProvider}
      authProvider={authProvider}
      dashboard={Dashboard}
      layout={AdminLayout}
      loginPage={LoginPage}
      theme={roadmateLightTheme}
      darkTheme={roadmateDarkTheme}
      requireAuth
    >
      <Resource name="users" list={UserList} show={UserShow} icon={PeopleIcon} options={{ label: 'Người dùng' }} />
      <Resource name="alerts" list={AlertList} show={AlertShow} icon={WarningAmberIcon} options={{ label: 'Cảnh báo SOS' }} />
      <Resource name="trips" list={TripList} show={TripShow} icon={RouteIcon} options={{ label: 'Chuyến đi' }} />
      <Resource name="groups" list={GroupList} show={GroupShow} icon={GroupsIcon} options={{ label: 'Nhóm đi phượt' }} />
      <Resource name="comments" list={CommentList} icon={CommentIcon} options={{ label: 'Bình luận' }} />
      <Resource name="audit-logs" list={AuditLogList} show={AuditLogShow} icon={HistoryIcon} options={{ label: 'Nhật ký quản trị' }} />
    </Admin>
  );
}
