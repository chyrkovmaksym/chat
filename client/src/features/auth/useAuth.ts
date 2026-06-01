import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { api } from '@/shared/api/http'
import { setTokens, clearTokens } from '@/features/auth/tokenStorage'
import { getPostLoginPath } from '@/app/router'
import { useChatStore } from '@/features/chat/chatStore'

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
      setTokens({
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
      setTokens({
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
      navigate('/login')
    },
  })
}
