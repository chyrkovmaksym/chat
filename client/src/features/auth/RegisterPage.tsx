import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthLayout } from '@/features/auth/AuthLayout'
import { useRegister } from '@/features/auth/useAuth'
import { ApiError } from '@/shared/api/http'
import { Button } from '@/shared/ui/button'
import { Input } from '@/shared/ui/input'

export function RegisterPage() {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const register = useRegister()

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    register.mutate({ username: username.trim(), password })
  }

  const error =
    register.error instanceof ApiError
      ? register.error.message
      : register.error
        ? 'Registration failed'
        : null

  return (
    <AuthLayout
      title="Create account"
      footer={
        <>
          Have an account?{' '}
          <Link to="/login" className="text-[var(--color-primary)] underline">
            Sign in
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
          <label className="mb-1 block text-sm font-medium">
            Password (min 8)
          </label>
          <Input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="new-password"
            minLength={8}
            required
          />
        </div>
        {error && (
          <p className="text-sm text-[var(--color-destructive)]">{error}</p>
        )}
        <Button type="submit" className="w-full" disabled={register.isPending}>
          {register.isPending ? 'Creating…' : 'Register'}
        </Button>
      </form>
    </AuthLayout>
  )
}
