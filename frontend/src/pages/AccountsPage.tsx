import { Link } from 'react-router-dom'
import { useAccounts } from '../hooks/useAccounts'
import LoadingSpinner from '../components/LoadingSpinner'

/** Formats a number as a dollar amount, always two decimal places. */
function fmt(n: number) {
  return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(n)
}

/**
 * Accounts overview — the landing page after sign-in.
 * Shows every account with its balance and a link to the transaction history.
 * The grid layout collapses to one column on small screens automatically.
 */
export default function AccountsPage() {
  const { accounts, loading, error } = useAccounts()

  if (loading) return <LoadingSpinner />
  if (error) return <div className="page"><div className="error-box">{error}</div></div>

  return (
    <div className="page">
      <h1 style={{ marginBottom: '1.25rem' }}>My Accounts</h1>
      <div className="grid-2">
        {accounts.map(account => (
          <Link key={account.id} to={`/accounts/${account.id}`} style={{ textDecoration: 'none' }}>
            <div className="card" style={{ cursor: 'pointer', transition: 'box-shadow .15s' }}
              onMouseEnter={e => (e.currentTarget.style.boxShadow = '0 4px 12px rgba(0,0,0,.12)')}
              onMouseLeave={e => (e.currentTarget.style.boxShadow = 'var(--shadow)')}>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '.5rem' }}>
                <span style={{ fontSize: '0.8rem', fontWeight: 600, textTransform: 'uppercase', color: 'var(--text-muted)', letterSpacing: '.06em' }}>
                  {account.type}
                </span>
                <span style={{ fontSize: '0.8rem', color: 'var(--text-muted)' }}>{account.maskedNumber}</span>
              </div>
              <div style={{ fontSize: '1.05rem', fontWeight: 500, marginBottom: '.25rem', color: 'var(--text)' }}>{account.name}</div>
              <div style={{ fontSize: '1.75rem', fontWeight: 700, color: account.balance < 0 ? 'var(--danger)' : 'var(--text)' }}>
                {fmt(account.balance)}
              </div>
              <div style={{ marginTop: '.75rem', fontSize: '0.82rem', color: 'var(--brand)' }}>View transactions →</div>
            </div>
          </Link>
        ))}
      </div>
    </div>
  )
}
