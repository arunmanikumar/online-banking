export interface User {
  id: string
  username: string
  fullName: string
}

export interface Account {
  id: string
  name: string
  maskedNumber: string
  type: 'Checking' | 'Savings' | 'Clearing'
  currency: string
  balance: number
}

export interface Transaction {
  id: number
  bookedAt: string
  description: string
  category: string
  type: 'debit' | 'credit'
  amount: number
  balanceAfter: number
  transferId: string | null
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface Payee {
  id: string
  name: string
  bankName: string
  maskedNumber: string
}

export type DestinationKind = 'OwnAccount' | 'Payee'

export interface TransferRequest {
  fromAccountId: string
  destinationKind: DestinationKind
  toAccountId?: string
  payeeId?: string
  amount: number
  note?: string
  idempotencyKey: string
}

export interface TransferResponse {
  id: string
  amount: number
  note: string
  createdAt: string
  fromAccountName: string
  toDescription: string
}

export interface ChatMessage {
  role: 'user' | 'assistant'
  content: string
  mocked?: boolean
}
