import { useState, useEffect, useCallback } from 'react'
import { useParams, Link } from 'react-router-dom'
import { getAccount, getTransactions, type TxnFilters } from '../api/accounts'
import type { Account, Transaction, PagedResponse } from '../api/types'
import LoadingSpinner from '../components/LoadingSpinner'

function fmt(n: number) {
  return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(n)
}
function fmtDate(iso: string) {
  return new Date(iso).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' })
}

/**
 * Transaction history for one account. Shows:
 *   - Account summary card at the top
 *   - Filter bar (date range, type, full-text search)
 *   - Paginated table, newest first
 *   - Running balance column (stored on the server, no recomputation needed)
 *
 * Why the running balance is accurate: it is persisted in the ledger_entry table
 * at write time inside the same database transaction as the balance update, so it
 * is always consistent even across restarts or concurrent updates.
 */
export default function TransactionsPage() {
  const { id } = useParams<{ id: string }>()
  const [account, setAccount] = useState<Account | null>(null)
  const [data, setData] = useState<PagedResponse<Transaction> | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [filters, setFilters] = useState<TxnFilters>({ page: 1, pageSize: 20 })

  const load = useCallback(() => {
    if (!id) return
    setLoading(true)
    Promise.all([getAccount(id), getTransactions(id, filters)])
      .then(([acc, txns]) => { setAccount(acc); setData(txns) })
      .catch(err => setError(err.response?.data?.title ?? 'Failed to load transactions.'))
      .finally(() => setLoading(false))
  }, [id, filters])

  useEffect(() => { load() }, [load])

  const setFilter = (partial: Partial<TxnFilters>) =>
    setFilters(prev => ({ ...prev, ...partial, page: 1 }))

  if (!account && loading) return <LoadingSpinner />

  return (
    <div className="page">
      <Link to="/" style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>← Back to accounts</Link>
      {account && (
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end', margin: '1rem 0' }}>
          <div>
            <h1 style={{ marginBottom: '.2rem' }}>{account.name}</h1>
            <span style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>{account.maskedNumber}</span>
          </div>
          <div style={{ textAlign: 'right' }}>
            <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '.06em' }}>Current balance</div>
            <div style={{ fontSize: '1.6rem', fontWeight: 700 }}>
              {new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(account.balance)}
            </div>
          </div>
        </div>
      )}

      {/* Filter bar */}
      <div className="card" style={{ marginBottom: '1rem', display: 'flex', flexWrap: 'wrap', gap: '.75rem', alignItems: 'flex-end' }}>
        <div className="field" style={{ marginBottom: 0, flex: '1 1 140px' }}>
          <label>From</label>
          <input type="date" value={filters.from ?? ''} onChange={e => setFilter({ from: e.target.value || undefined })} />
        </div>
        <div className="field" style={{ marginBottom: 0, flex: '1 1 140px' }}>
          <label>To</label>
          <input type="date" value={filters.to ?? ''} onChange={e => setFilter({ to: e.target.value || undefined })} />
        </div>
        <div className="field" style={{ marginBottom: 0, flex: '1 1 120px' }}>
          <label>Type</label>
          <select value={filters.type ?? ''} onChange={e => setFilter({ type: e.target.value || undefined })}>
            <option value="">All</option>
            <option value="debit">Debit</option>
            <option value="credit">Credit</option>
          </select>
        </div>
        <div className="field" style={{ marginBottom: 0, flex: '2 1 200px' }}>
          <label>Search</label>
          <input placeholder="Description or category" value={filters.search ?? ''}
            onChange={e => setFilter({ search: e.target.value || undefined })} />
        </div>
        <button className="btn btn-secondary" onClick={() => setFilters({ page: 1, pageSize: 20 })} style={{ alignSelf: 'flex-end' }}>
          Clear
        </button>
      </div>

      {error && <div className="error-box">{error}</div>}

      {loading ? <LoadingSpinner text="Loading transactions…" /> : data && (
        <>
          <div style={{ marginBottom: '0.5rem', fontSize: '0.85rem', color: 'var(--text-muted)' }}>
            {data.totalCount} transaction{data.totalCount !== 1 ? 's' : ''}
            {data.totalPages > 1 && ` · page ${data.page} of ${data.totalPages}`}
          </div>
          <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
            <table>
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Description</th>
                  <th>Category</th>
                  <th style={{ textAlign: 'right' }}>Amount</th>
                  <th style={{ textAlign: 'right' }}>Balance</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map(tx => (
                  <tr key={tx.id}>
                    <td style={{ whiteSpace: 'nowrap', color: 'var(--text-muted)', fontSize: '0.85rem' }}>{fmtDate(tx.bookedAt)}</td>
                    <td>{tx.description}</td>
                    <td style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>{tx.category}</td>
                    <td style={{ textAlign: 'right' }}>
                      <span className={tx.type === 'debit' ? 'badge-debit' : 'badge-credit'}>
                        {tx.type === 'debit' ? '−' : '+'}{fmt(tx.amount)}
                      </span>
                    </td>
                    <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>{fmt(tx.balanceAfter)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Pagination */}
          {data.totalPages > 1 && (
            <div style={{ display: 'flex', gap: '.5rem', justifyContent: 'center', marginTop: '1rem' }}>
              <button className="btn btn-secondary" disabled={data.page <= 1}
                onClick={() => setFilters(prev => ({ ...prev, page: prev.page! - 1 }))}>← Prev</button>
              <span style={{ lineHeight: '2.1rem', fontSize: '0.85rem', color: 'var(--text-muted)' }}>
                {data.page} / {data.totalPages}
              </span>
              <button className="btn btn-secondary" disabled={data.page >= data.totalPages}
                onClick={() => setFilters(prev => ({ ...prev, page: prev.page! + 1 }))}>Next →</button>
            </div>
          )}
        </>
      )}
    </div>
  )
}
