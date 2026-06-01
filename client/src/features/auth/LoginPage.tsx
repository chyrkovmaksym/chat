import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthLayout } from '@/features/auth/AuthLayout'
import { useLogin } from '@/features/auth/useAuth'
import { ApiError } from '@/shared/api/http'
import { Button } from '@/shared/ui/button'
import { Input } from '@/shared/ui/input'

export function LoginPage() {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const login = useLogin()

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    login.mutate({ username: username.trim(), password })
  }

  const error =
    login.error instanceof ApiError
      ? login.error.message
      : login.error
        ? 'Login failed'
        : null

  return (
    <AuthLayout
      title="Sign in"
      footer={
        <>
          No account?{' '}
          <Link to="/register" className="text-[var(--color-primary)] underline">
            Register
          </Link>
        </>
      }
    >
      <form onSubmit={handleSubmit} className="space-y-3">
        <div>
          <label className="mb-1 block text-sm font-medium">Username</label>
          <Input
            value={username}
            onChange={(e) => setUsername(e.target.value)}
            autoComplete="username"
            required
          />
        </div>
        <div>
          <label className="mb-1 block text-sm font-medium">Password</label>
          <Input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
            minLength={8}
            required
          />
        </div>
        {error && (
          <p className="text-sm text-[var(--color-destructive)]">{error}</p>
        )}
        <Button type="submit" className="w-full" disabled={login.isPending}>
          {login.isPending ? 'Signing in…' : 'Sign in'}
        </Button>
      </form>
    </AuthLayout>
  )
}
