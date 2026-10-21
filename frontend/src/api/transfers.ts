import client from './client'
import type { TransferRequest, TransferResponse } from './types'
export const createTransfer = (req: TransferRequest) =>
  client.post<TransferResponse>('/transfers', req).then(r => r.data)
