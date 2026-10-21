import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom'
import { AuthProvider, useAuth } from './context/AuthContext'
import Nav from './components/Nav'
import LoadingSpinner from './components/LoadingSpinner'
import LoginPage from './pages/LoginPage'
import AccountsPage from './pages/AccountsPage'
import TransactionsPage from './pages/TransactionsPage'
import TransferPage from './pages/TransferPage'
import AssistantPage from './pages/AssistantPage'
import NotFoundPage from './pages/NotFoundPage'
import type { ReactNode } from 'react'

/**
 * Guards routes that require sign-in. If the auth state is still loading (the initial /me
 * call hasn't returned yet) we show a spinner to avoid a flicker to the login page.
 */
function PrivateRoute({ children }: { children: ReactNode }) {
  const { user, loading } = useAuth()
  if (loading) return <LoadingSpinner text="Restoring session…" />
  if (!user) return <Navigate to="/login" replace />
  return <>{children}</>
}

function AppRoutes() {
  const { user } = useAuth()
  return (
    <>
      <Nav />
      <Routes>
        <Route path="/login" element={user ? <Navigate to="/" replace /> : <LoginPage />} />
        <Route path="/" element={<PrivateRoute><AccountsPage /></PrivateRoute>} />
        <Route path="/accounts/:id" element={<PrivateRoute><TransactionsPage /></PrivateRoute>} />
        <Route path="/transfer" element={<PrivateRoute><TransferPage /></PrivateRoute>} />
        <Route path="/assistant" element={<PrivateRoute><AssistantPage /></PrivateRoute>} />
        <Route path="*" element={<NotFoundPage />} />
      </Routes>
    </>
  )
}

export default function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <AppRoutes />
      </AuthProvider>
    </BrowserRouter>
  )
}
