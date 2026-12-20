import { PropsWithChildren, useState } from 'react';
import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { toast } from 'sonner';
import { ApiError, isAbortError, toErrorMessage } from '@/platform/api/api-error';
import { translateText } from '@/shared/lib/i18n-core';

function handleRequestError(error: Error) {
  if (!isAbortError(error)) {
    toast.error(toErrorMessage(error, translateText('Request failed.')));
  }
}

export function QueryProvider({ children }: PropsWithChildren) {
  const [queryClient] = useState(
    () =>
      new QueryClient({
        defaultOptions: {
          queries: {
            retry: (count, error) =>
              count < 1 && error instanceof ApiError && (error.status === 0 || error.status >= 500),
            retryOnMount: false,
            refetchOnWindowFocus: false,
            staleTime: 30_000,
          },
          mutations: {
            retry: 0,
          },
        },
        queryCache: new QueryCache({
          onError: handleRequestError,
        }),
        mutationCache: new MutationCache({
          onError: handleRequestError,
        }),
      }),
  );

  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>;
}
