import { Admin } from 'react-admin';
import { authProvider } from './providers/authProvider';
import { dataProvider } from './providers/dataProvider';
import { AdminLayout } from './components/AdminLayout';
import { LoginPage } from './components/LoginPage';
import { Dashboard } from './pages/Dashboard';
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
    />
  );
}
