import { Admin, Resource } from 'react-admin';
import PeopleRoundedIcon from '@mui/icons-material/PeopleRounded';
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded';
import RouteRoundedIcon from '@mui/icons-material/RouteRounded';
import GroupsRoundedIcon from '@mui/icons-material/GroupsRounded';
import CommentRoundedIcon from '@mui/icons-material/CommentRounded';
import HistoryRoundedIcon from '@mui/icons-material/HistoryRounded';
import { authProvider } from './providers/authProvider';
import { dataProvider } from './providers/dataProvider';
import { viI18nProvider } from './i18n/viI18nProvider';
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
      i18nProvider={viI18nProvider}
      dashboard={Dashboard}
      layout={AdminLayout}
      loginPage={LoginPage}
      theme={roadmateLightTheme}
      darkTheme={roadmateDarkTheme}
      requireAuth
    >
      <Resource name="users" list={UserList} show={UserShow} icon={PeopleRoundedIcon} options={{ label: 'Người dùng' }} />
      <Resource name="alerts" list={AlertList} show={AlertShow} icon={WarningAmberRoundedIcon} options={{ label: 'Cảnh báo SOS' }} />
      <Resource name="trips" list={TripList} show={TripShow} icon={RouteRoundedIcon} options={{ label: 'Chuyến đi' }} />
      <Resource name="groups" list={GroupList} show={GroupShow} icon={GroupsRoundedIcon} options={{ label: 'Nhóm đi phượt' }} />
      <Resource name="comments" list={CommentList} icon={CommentRoundedIcon} options={{ label: 'Bình luận' }} />
      <Resource name="audit-logs" list={AuditLogList} show={AuditLogShow} icon={HistoryRoundedIcon} options={{ label: 'Nhật ký quản trị' }} />
    </Admin>
  );
}
