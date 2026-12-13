import {
  MutationCache,
  QueryCache,
  QueryClient,
} from '@tanstack/react-query'
import { ApiError } from './api'

export function createQueryClient(): QueryClient {
  const handleError = (error: unknown) => {
    if (error instanceof ApiError && error.status === 401) {
      client.setQueryData(['session'], null)
    }
  }

  const client: QueryClient = new QueryClient({
    queryCache: new QueryCache({
      onError: handleError,
    }),
    mutationCache: new MutationCache({
      onError: handleError,
    }),
    defaultOptions: {
      queries: {
        retry: false,
        staleTime: 0,
        gcTime: 0,
        refetchOnWindowFocus: 'always',
      },
      mutations: {
        retry: false,
      },
    },
  })

  return client
}