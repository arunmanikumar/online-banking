import client from './client'
export const chat = (message: string) =>
  client.post<{ reply: string; mocked: boolean }>('/assistant/chat', { message }).then(r => r.data)
