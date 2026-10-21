import client from './client'
import type { Account, Transaction, PagedResponse } from './types'

export const listAccounts = () =>
  client.get<Account[]>('/accounts').then(r => r.data)

export const getAccount = (id: string) =>
  client.get<Account>(`/accounts/${id}`).then(r => r.data)

export interface TxnFilters {
  from?: string; to?: string; type?: string; search?: string; page?: number; pageSize?: number
}
export const getTransactions = (accountId: string, filters: TxnFilters = {}) => {
  const params = new URLSearchParams()
  if (filters.from)     params.set('from', filters.from)
  if (filters.to)       params.set('to', filters.to)
  if (filters.type)     params.set('type', filters.type)
  if (filters.search)   params.set('search', filters.search)
  if (filters.page)     params.set('page', String(filters.page))
  if (filters.pageSize) params.set('pageSize', String(filters.pageSize))
  return client.get<PagedResponse<Transaction>>(`/accounts/${accountId}/transactions?${params}`).then(r => r.data)
}
