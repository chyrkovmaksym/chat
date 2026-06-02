import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { api } from '@/shared/api/http'
import { clearSession, setSessionFromTokens } from '@/features/auth/authSession'
import { setTokens, clearTokens } from '@/features/auth/tokenStorage'
import { getPostLoginPath } from '@/app/router'
import { useChatStore } from '@/features/chat/chatStore'

function persistAuth(tokens: {
  accessToken: string
  refreshToken: string
}) {
  setTokens(tokens)
  setSessionFromTokens(tokens)
}

export function useLogin() {
  const navigate = useNavigate()
  return useMutation({
    mutationFn: ({
      username,
      password,
    }: {
      username: string
      password: string
    }) => api.login(username, password),
    onSuccess: (data) => {
      persistAuth({
        accessToken: data.accessToken,
        refreshToken: data.refreshToken,
      })
      navigate(getPostLoginPath())
    },
  })
}

export function useRegister() {
  const navigate = useNavigate()
  return useMutation({
    mutationFn: ({
      username,
      password,
    }: {
      username: string
      password: string
    }) => api.register(username, password),
    onSuccess: (data) => {
      persistAuth({
        accessToken: data.accessToken,
        refreshToken: data.refreshToken,
      })
      navigate(getPostLoginPath())
    },
  })
}

export function useLogout() {
  const navigate = useNavigate()
  const logoutReset = useChatStore((s) => s.logoutReset)
  return useMutation({
    mutationFn: () => api.logout(),
    onSettled: () => {
      logoutReset()
      clearTokens()
      clearSession()
      navigate('/login')
    },
  })
}
