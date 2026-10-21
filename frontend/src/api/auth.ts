import client from './client'
import type { User } from './types'

export const login = (username: string, password: string) =>
  client.post<User>('/auth/login', { username, password }).then(r => r.data)

export const logout = () => client.post('/auth/logout')

export const getMe = () => client.get<User>('/auth/me').then(r => r.data)
