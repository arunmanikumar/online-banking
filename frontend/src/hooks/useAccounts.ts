import { useState, useEffect } from 'react'
import { listAccounts } from '../api/accounts'
import type { Account } from '../api/types'

export function useAccounts() {
  const [accounts, setAccounts] = useState<Account[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const refresh = () => {
    setLoading(true)
    listAccounts()
      .then(setAccounts)
      .catch(err => setError(err.response?.data?.title ?? 'Failed to load accounts.'))
      .finally(() => setLoading(false))
  }

  useEffect(refresh, [])
  return { accounts, loading, error, refresh }
}
