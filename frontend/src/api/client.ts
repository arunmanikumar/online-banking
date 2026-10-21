import axios from 'axios'

/**
 * Single Axios instance for all API calls.
 *
 * Why `withCredentials: true`: the backend uses HttpOnly cookies for sessions.
 * Cookies are not sent on cross-origin requests unless this flag is set.
 * Because we proxy through Vite in dev, both the React app and the API look
 * like they're on localhost:5173, so this is a safety net for future setups.
 *
 * Error handling: we let 4xx / 5xx bubble as AxiosErrors so calling code can
 * extract the problem-details JSON from `error.response.data`.
 */
const client = axios.create({
  baseURL: '/api',
  withCredentials: true,
  headers: { 'Content-Type': 'application/json' },
})

export default client
