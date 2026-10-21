import client from './client'
import type { Payee } from './types'
export const listPayees = () => client.get<Payee[]>('/payees').then(r => r.data)
