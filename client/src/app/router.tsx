import { createBrowserRouter, Navigate } from 'react-router-dom'
import { AuthGuard } from '@/app/AuthGuard'
import { LoginPage } from '@/features/auth/LoginPage'
import { RegisterPage } from '@/features/auth/RegisterPage'
import { ChatPage } from '@/features/chat/ChatPage'
import { GroupChatRoute } from '@/features/chat/GroupChatRoute'
import { LegacyPrivateRedirect } from '@/features/chat/LegacyChatRedirect'
import { SettingsPage } from '@/features/settings/SettingsPage'
import { loadLastPath } from '@/features/chat/persistence'
import { isSessionAuthenticated } from '@/features/auth/authSession'

export const router = createBrowserRouter([
  {
    path: '/',
    element: (
      <Navigate to={isSessionAuthenticated() ? '/chat' : '/login'} replace />
    ),
  },
  { path: '/login', element: <LoginPage /> },
  { path: '/register', element: <RegisterPage /> },
  {
    element: <AuthGuard />,
    children: [
      { path: '/chat', element: <ChatPage /> },
      { path: '/chat/p/:userId', element: <ChatPage /> },
      { path: '/chat/g/:groupId', element: <GroupChatRoute /> },
      { path: '/chat/u/:username', element: <LegacyPrivateRedirect /> },
      { path: '/settings', element: <SettingsPage /> },
    ],
  },
])

export function getPostLoginPath(): string {
  const last = loadLastPath()
  if (last && /^\/chat\/(p|g)\//.test(last)) return last
  if (last && /^\/chat\/u\//.test(last)) return last
  return '/chat'
}
