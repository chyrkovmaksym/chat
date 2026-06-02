import { Navigate, Outlet } from 'react-router-dom'
import { isSessionAuthenticated } from '@/features/auth/authSession'

export function AuthGuard() {
  if (!isSessionAuthenticated()) {
    return <Navigate to="/login" replace />
  }
  return <Outlet />
}
