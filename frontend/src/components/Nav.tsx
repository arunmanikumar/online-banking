import { Link, useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'

export default function Nav() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()

  const handleLogout = async () => {
    await logout()
    navigate('/login')
  }

  return (
    <nav className="nav">
      <Link to="/" className="nav-brand">🏦 Feathers Bank</Link>
      {user && (
        <>
          <Link to="/">Accounts</Link>
          <Link to="/transfer">Transfer</Link>
          <Link to="/assistant">Assistant</Link>
          <span style={{ marginLeft: 'auto', fontSize: '0.85rem', color: '#94a3b8' }}>
            {user.fullName}
          </span>
          <button className="btn btn-secondary" style={{ padding: '0.3rem 0.9rem', fontSize: '0.85rem' }} onClick={handleLogout}>
            Sign out
          </button>
        </>
      )}
    </nav>
  )
}
