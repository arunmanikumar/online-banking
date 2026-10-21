import { useState, useRef, useEffect, type FormEvent, type KeyboardEvent } from 'react'
import { chat } from '../api/assistant'
import type { ChatMessage } from '../api/types'

/**
 * AI Banking Assistant page.
 * Read-only: the assistant can answer questions about balances and transactions
 * but cannot initiate any action (transfer, login, etc.).
 * Mocked responses are clearly labelled so users know when the real LLM isn't active.
 */
export default function AssistantPage() {
  const [messages, setMessages] = useState<ChatMessage[]>([
    {
      role: 'assistant',
      content: 'Hi! I\'m your banking assistant. I can answer questions about your accounts and transactions. Try asking:\n• "What is my checking balance?"\n• "How much did I spend on groceries this month?"\n• "Show my last five transactions."',
    },
  ])
  const [input, setInput] = useState('')
  const [loading, setLoading] = useState(false)
  const bottomRef = useRef<HTMLDivElement>(null)

  // Auto-scroll to the latest message whenever messages change.
  useEffect(() => { bottomRef.current?.scrollIntoView({ behavior: 'smooth' }) }, [messages])

  const send = async (message: string) => {
    if (!message.trim() || loading) return
    const userMsg: ChatMessage = { role: 'user', content: message.trim() }
    setMessages(prev => [...prev, userMsg])
    setInput('')
    setLoading(true)
    try {
      const { reply, mocked } = await chat(message.trim())
      setMessages(prev => [...prev, { role: 'assistant', content: reply, mocked }])
    } catch {
      setMessages(prev => [...prev, { role: 'assistant', content: 'Sorry, something went wrong. Please try again.' }])
    } finally {
      setLoading(false)
    }
  }

  const handleSubmit = (e: FormEvent) => { e.preventDefault(); send(input) }
  const handleKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(input) }
  }

  return (
    <div className="page" style={{ maxWidth: 640, display: 'flex', flexDirection: 'column', height: 'calc(100vh - 56px)' }}>
      <h1 style={{ marginBottom: '1rem', flexShrink: 0 }}>Banking Assistant</h1>
      <div className="card" style={{ flex: 1, display: 'flex', flexDirection: 'column', overflow: 'hidden', padding: 0 }}>
        {/* Message list */}
        <div style={{ flex: 1, overflowY: 'auto', padding: '1rem', display: 'flex', flexDirection: 'column', gap: '0.75rem' }}>
          {messages.map((msg, i) => (
            <div key={i} style={{ display: 'flex', flexDirection: 'column', alignItems: msg.role === 'user' ? 'flex-end' : 'flex-start' }}>
              <div className={`chat-bubble ${msg.role}`} style={{ whiteSpace: 'pre-wrap' }}>
                {msg.content}
              </div>
              {msg.mocked && (
                <span style={{ fontSize: '0.7rem', color: 'var(--text-muted)', marginTop: '.2rem' }}>
                  Mock response — configure Anthropic API key for live answers
                </span>
              )}
            </div>
          ))}
          {loading && (
            <div style={{ alignSelf: 'flex-start' }}>
              <div className="chat-bubble assistant" style={{ color: 'var(--text-muted)' }}>Thinking…</div>
            </div>
          )}
          <div ref={bottomRef} />
        </div>
        {/* Input area */}
        <form onSubmit={handleSubmit} style={{ borderTop: '1px solid var(--border)', padding: '.75rem', display: 'flex', gap: '.5rem' }}>
          <textarea
            rows={1}
            placeholder="Ask about your accounts…"
            value={input}
            onChange={e => setInput(e.target.value)}
            onKeyDown={handleKeyDown}
            style={{ flex: 1, resize: 'none', fontFamily: 'inherit' }}
            disabled={loading}
          />
          <button className="btn btn-primary" type="submit" disabled={loading || !input.trim()} style={{ alignSelf: 'flex-end' }}>
            Send
          </button>
        </form>
      </div>
    </div>
  )
}
