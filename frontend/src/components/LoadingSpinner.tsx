export default function LoadingSpinner({ text = 'Loading…' }: { text?: string }) {
  return (
    <div style={{ textAlign: 'center', padding: '3rem', color: 'var(--text-muted)' }}>
      <div style={{ fontSize: '1.5rem', marginBottom: '0.5rem' }}>⏳</div>
      {text}
    </div>
  )
}
