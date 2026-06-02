import type {
  AuditEventsResponse,
  AuthTokensResponse,
  CreateGroupResponse,
  FileUploadResponse,
  GroupMembersResponse,
  MessageHistoryResponse,
  ResolveUsersResponse,
  UserProfileResponse,
  UserSearchResponse,
} from '@/entities/protocol'
import { getApiUrl } from '@/shared/config/urls'
import { clearTokens, getTokens, setTokens } from '@/features/auth/tokenStorage'
import { clearSession, setSessionFromTokens } from '@/features/auth/authSession'

export class ApiError extends Error {
  status: number

  constructor(message: string, status: number) {
    super(message)
    this.status = status
  }
}

let refreshPromise: Promise<boolean> | null = null

async function refreshTokens(): Promise<boolean> {
  const tokens = getTokens()
  if (!tokens?.refreshToken) return false

  const res = await fetch(`${getApiUrl()}/api/auth/refresh`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken: tokens.refreshToken }),
  })

  if (!res.ok) {
    clearTokens()
    clearSession()
    return false
  }

  const body = (await res.json()) as AuthTokensResponse
  const refreshed = {
    accessToken: body.accessToken,
    refreshToken: body.refreshToken,
  }
  setTokens(refreshed)
  setSessionFromTokens(refreshed)
  return true
}

async function ensureRefresh(): Promise<boolean> {
  if (!refreshPromise) {
    refreshPromise = refreshTokens().finally(() => {
      refreshPromise = null
    })
  }
  return refreshPromise
}

async function request<T>(
  path: string,
  init: RequestInit = {},
  retry = true,
): Promise<T> {
  const tokens = getTokens()
  const headers = new Headers(init.headers)
  if (tokens?.accessToken) {
    headers.set('Authorization', `Bearer ${tokens.accessToken}`)
  }
  if (init.body && !(init.body instanceof FormData)) {
    headers.set('Content-Type', 'application/json')
  }

  const res = await fetch(`${getApiUrl()}${path}`, { ...init, headers })

  if (res.status === 401 && retry) {
    const ok = await ensureRefresh()
    if (ok) return request<T>(path, init, false)
    throw new ApiError('Session expired', 401)
  }

  if (!res.ok) {
    let message = res.statusText
    try {
      const err = (await res.json()) as { message?: string }
      if (err.message) message = err.message
    } catch {
      /* ignore */
    }
    throw new ApiError(message, res.status)
  }

  if (res.status === 204) return undefined as T
  return (await res.json()) as T
}

export const api = {
  register(username: string, password: string) {
    return request<AuthTokensResponse>('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    })
  },

  login(username: string, password: string) {
    return request<AuthTokensResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    })
  },

  logout() {
    const tokens = getTokens()
    if (!tokens) return Promise.resolve()
    return request<void>('/api/auth/logout', {
      method: 'POST',
      body: JSON.stringify({ refreshToken: tokens.refreshToken }),
    }).catch(() => undefined)
  },

  uploadFile(
    file: File,
    onProgress?: (pct: number) => void,
  ): Promise<FileUploadResponse> {
    return new Promise((resolve, reject) => {
      const tokens = getTokens()
      const xhr = new XMLHttpRequest()
      const form = new FormData()
      form.append('file', file)

      xhr.open('POST', `${getApiUrl()}/api/files`)
      if (tokens?.accessToken) {
        xhr.setRequestHeader('Authorization', `Bearer ${tokens.accessToken}`)
      }

      xhr.upload.onprogress = (e) => {
        if (e.lengthComputable && onProgress) {
          onProgress(Math.round((e.loaded / e.total) * 100))
        }
      }

      xhr.onload = async () => {
        if (xhr.status === 401) {
          const ok = await ensureRefresh()
          if (ok) {
            api.uploadFile(file, onProgress).then(resolve).catch(reject)
            return
          }
          reject(new ApiError('Session expired', 401))
          return
        }
        if (xhr.status >= 200 && xhr.status < 300) {
          try {
            resolve(JSON.parse(xhr.responseText) as FileUploadResponse)
          } catch {
            reject(new ApiError('Invalid response', xhr.status))
          }
          return
        }
        let message = xhr.statusText
        try {
          const err = JSON.parse(xhr.responseText) as { message?: string }
          if (err.message) message = err.message
        } catch {
          /* ignore */
        }
        reject(new ApiError(message, xhr.status))
      }

      xhr.onerror = () => reject(new ApiError('Network error', 0))
      xhr.send(form)
    })
  },

  async downloadFile(fileId: string): Promise<Blob> {
    const tokens = getTokens()
    const res = await fetch(`${getApiUrl()}/api/files/${fileId}`, {
      headers: tokens?.accessToken
        ? { Authorization: `Bearer ${tokens.accessToken}` }
        : {},
    })

    if (res.status === 401) {
      const ok = await ensureRefresh()
      if (ok) return api.downloadFile(fileId)
      throw new ApiError('Session expired', 401)
    }

    if (!res.ok) throw new ApiError(res.statusText, res.status)
    return res.blob()
  },

  fetchPrivateHistory(userId: string, limit = 100) {
    return request<MessageHistoryResponse>(
      `/api/conversations/private/${userId}/messages?limit=${limit}`,
    )
  },

  fetchGroupHistory(groupId: string, limit = 100) {
    return request<MessageHistoryResponse>(
      `/api/conversations/groups/${groupId}/messages?limit=${limit}`,
    )
  },

  searchUsers(query: string, limit = 20) {
    return request<UserSearchResponse>(
      `/api/users/search?q=${encodeURIComponent(query)}&limit=${limit}`,
    )
  },

  resolveUsers(usernames: string[]) {
    if (usernames.length === 0) {
      return Promise.resolve({ users: [] } as ResolveUsersResponse)
    }
    return request<ResolveUsersResponse>(
      `/api/users/resolve?usernames=${encodeURIComponent(usernames.join(','))}`,
    )
  },

  fetchUser(userId: string) {
    return request<UserProfileResponse>(`/api/users/${userId}`)
  },

  createGroup(name: string) {
    return request<CreateGroupResponse>('/api/groups', {
      method: 'POST',
      body: JSON.stringify({ name }),
    })
  },

  addGroupMember(groupId: string, username: string) {
    return request<void>(`/api/groups/${groupId}/members`, {
      method: 'POST',
      body: JSON.stringify({ username }),
    })
  },

  deleteGroup(groupId: string) {
    return request<void>(`/api/groups/${groupId}`, { method: 'DELETE' })
  },

  listGroupMembers(groupId: string) {
    return request<GroupMembersResponse>(`/api/groups/${groupId}/members`)
  },

  deletePrivateConversation(userId: string) {
    return request<void>(`/api/conversations/private/${userId}`, {
      method: 'DELETE',
    })
  },

  fetchAuditEvents(limit = 50) {
    const take = Math.min(Math.max(limit, 1), 100)
    return request<AuditEventsResponse>(`/api/audit/events?limit=${take}`)
  },
}
