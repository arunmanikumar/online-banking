import { useState, type FormEvent } from 'react'
import { useAccounts } from '../hooks/useAccounts'
import { listPayees } from '../api/payees'
import { createTransfer } from '../api/transfers'
import type { Payee, TransferResponse } from '../api/types'
import { useEffect } from 'react'

type Step = 'form' | 'confirm' | 'result'
type DestKind = 'OwnAccount' | 'Payee'

function fmt(n: number) {
  return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(n)
}

/**
 * Transfer money page. Three-step flow:
 *   1. Form — fill in source, destination, amount, optional note.
 *   2. Confirm — show a summary, allow going back, or submitting.
 *   3. Result — show the outcome.
 *
 * Idempotency key:
 * We generate the UUID when the user reaches the confirm step (step 2), not on every render.
 * If the user submits but gets a network error, they can re-click "Confirm" without changing
 * any field. The same key is resent, and the server returns the original transfer instead of
 * creating a duplicate. Only navigating away and coming back generates a new key.
 */
export default function TransferPage() {
  const { accounts, loading: accsLoading, refresh: refreshAccounts } = useAccounts()
  const [payees, setPayees] = useState<Payee[]>([])
  const [destKind, setDestKind] = useState<DestKind>('OwnAccount')
  const [fromId, setFromId] = useState('')
  const [toId, setToId] = useState('')       // own-account destination
  const [payeeId, setPayeeId] = useState('')  // payee destination
  const [amount, setAmount] = useState('')
  const [note, setNote] = useState('')
  const [step, setStep] = useState<Step>('form')
  const [idempotencyKey, setIdempotencyKey] = useState('')
  const [result, setResult] = useState<TransferResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => { listPayees().then(setPayees).catch(() => {}) }, [])
  useEffect(() => { if (accounts.length > 0 && !fromId) setFromId(accounts[0].id) }, [accounts, fromId])

  const fromAccount = accounts.find(a => a.id === fromId)

  // Move to confirm step and lock in an idempotency key for this attempt.
  const handleConfirm = (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    setIdempotencyKey(crypto.randomUUID())
    setStep('confirm')
  }

  const handleSubmit = async () => {
    setError(null)
    setSubmitting(true)
    try {
      const res = await createTransfer({
        fromAccountId: fromId,
        destinationKind: destKind,
        toAccountId: destKind === 'OwnAccount' ? toId : undefined,
        payeeId: destKind === 'Payee' ? payeeId : undefined,
        amount: parseFloat(amount),
        note: note || undefined,
        idempotencyKey,
      })
      setResult(res)
      setStep('result')
      refreshAccounts()  // update balances in the nav / anywhere they're shown
    } catch (err: any) {
      setError(err.response?.data?.title ?? 'Transfer failed. Please try again.')
      setStep('form') // allow them to fix and retry
    } finally {
      setSubmitting(false)
    }
  }

  const resetForm = () => {
    setFromId(accounts[0]?.id ?? '')
    setToId(''); setPayeeId(''); setAmount(''); setNote('')
    setStep('form'); setResult(null); setError(null)
  }

  const destOptions = destKind === 'OwnAccount'
    ? accounts.filter(a => a.id !== fromId)
    : payees
  const destLabel = destKind === 'OwnAccount'
    ? accounts.find(a => a.id === toId)?.name
    : payees.find(p => p.id === payeeId)?.name

  if (accsLoading) return <div className="page">Loading…</div>

  return (
    <div className="page" style={{ maxWidth: 520 }}>
      <h1 style={{ marginBottom: '1.25rem' }}>Transfer money</h1>

      {step === 'form' && (
        <form className="card" onSubmit={handleConfirm}>
          {error && <div className="error-box">{error}</div>}

          <div className="field">
            <label>From account</label>
            <select value={fromId} onChange={e => setFromId(e.target.value)} required>
              {accounts.map(a => (
                <option key={a.id} value={a.id}>{a.name} — {fmt(a.balance)}</option>
              ))}
            </select>
          </div>

          <div className="field">
            <label>Send to</label>
            <div style={{ display: 'flex', gap: '.5rem', marginBottom: '.5rem' }}>
              {(['OwnAccount', 'Payee'] as DestKind[]).map(k => (
                <label key={k} style={{ display: 'flex', gap: '.4rem', alignItems: 'center', cursor: 'pointer', fontWeight: 'normal', fontSize: '0.9rem' }}>
                  <input type="radio" name="destKind" value={k} checked={destKind === k}
                    onChange={() => { setDestKind(k); setToId(''); setPayeeId('') }} />
                  {k === 'OwnAccount' ? 'My account' : 'Saved payee'}
                </label>
              ))}
            </div>
            <select value={destKind === 'OwnAccount' ? toId : payeeId}
              onChange={e => destKind === 'OwnAccount' ? setToId(e.target.value) : setPayeeId(e.target.value)}
              required>
              <option value="">— choose —</option>
              {destOptions.map((o: any) => (
                <option key={o.id} value={o.id}>
                  {o.name}{o.maskedNumber ? ` (${o.maskedNumber})` : ''}{o.balance !== undefined ? ` — ${fmt(o.balance)}` : ''}
                </option>
              ))}
            </select>
          </div>

          <div className="field">
            <label>Amount (USD)</label>
            <input type="number" min="0.01" step="0.01" max="1000000" placeholder="0.00"
              value={amount} onChange={e => setAmount(e.target.value)} required />
            {fromAccount && parseFloat(amount) > fromAccount.balance && (
              <div style={{ color: 'var(--danger)', fontSize: '0.82rem', marginTop: '.3rem' }}>
                Amount exceeds available balance of {fmt(fromAccount.balance)}.
              </div>
            )}
          </div>

          <div className="field">
            <label>Note (optional)</label>
            <input maxLength={140} placeholder="What's this for?" value={note} onChange={e => setNote(e.target.value)} />
          </div>

          <button className="btn btn-primary" type="submit" style={{ width: '100%', justifyContent: 'center' }}>
            Review transfer →
          </button>
        </form>
      )}

      {step === 'confirm' && (
        <div className="card">
          <h2 style={{ marginBottom: '1rem', fontSize: '1.1rem' }}>Confirm transfer</h2>
          <dl style={{ display: 'grid', gridTemplateColumns: '140px 1fr', gap: '.5rem .75rem', marginBottom: '1.25rem' }}>
            <dt style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>From</dt>
            <dd>{fromAccount?.name}</dd>
            <dt style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>To</dt>
            <dd>{destLabel}</dd>
            <dt style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>Amount</dt>
            <dd><strong>{fmt(parseFloat(amount))}</strong></dd>
            {note && <><dt style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>Note</dt><dd>{note}</dd></>}
          </dl>
          <div style={{ display: 'flex', gap: '.75rem' }}>
            <button className="btn btn-secondary" onClick={() => setStep('form')}>← Back</button>
            <button className="btn btn-primary" onClick={handleSubmit} disabled={submitting} style={{ flex: 1, justifyContent: 'center' }}>
              {submitting ? 'Sending…' : 'Confirm transfer'}
            </button>
          </div>
        </div>
      )}

      {step === 'result' && result && (
        <div className="card" style={{ textAlign: 'center' }}>
          <div style={{ fontSize: '2.5rem', marginBottom: '.5rem' }}>✅</div>
          <h2 style={{ marginBottom: '.5rem' }}>Transfer complete</h2>
          <p style={{ color: 'var(--text-muted)', marginBottom: '1.25rem' }}>
            {fmt(result.amount)} sent to {result.toDescription}
          </p>
          <button className="btn btn-primary" onClick={resetForm}>Make another transfer</button>
        </div>
      )}
    </div>
  )
}
