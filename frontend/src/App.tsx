import { useState } from 'react';
import { clearAuth, getEmail, getToken } from './api';
import AuthPage from './pages/AuthPage';
import TasksPage from './pages/TasksPage';

export default function App() {
  const [email, setEmail] = useState<string | null>(() =>
    getToken() ? getEmail() : null,
  );

  function handleSignOut() {
    clearAuth();
    setEmail(null);
  }

  if (!email) {
    return <AuthPage onAuthenticated={setEmail} />;
  }

  return <TasksPage email={email} onSignOut={handleSignOut} />;
}
