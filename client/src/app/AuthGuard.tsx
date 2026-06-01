import { Navigate, Outlet } from 'react-router-dom'
import { isAuthenticated } from '@/features/auth/tokenStorage'

export function AuthGuard() {
  if (!isAuthenticated()) {
    return <Navigate to="/login" replace />
  }
  return <Outlet />
}
