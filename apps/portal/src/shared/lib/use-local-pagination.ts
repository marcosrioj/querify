import { useCallback, useMemo, useState } from 'react';
import { useClampedPage } from '@/shared/lib/use-clamped-page';

export function useLocalPagination<T>({
  items,
  defaultPageSize = 5,
}: {
  items: T[];
  defaultPageSize?: number;
}) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSizeState] = useState(defaultPageSize);
  const totalCount = items.length;

  useClampedPage({ page, pageSize, setPage }, totalCount);

  const pagedItems = useMemo(() => {
    const startIndex = (page - 1) * pageSize;
    return items.slice(startIndex, startIndex + pageSize);
  }, [items, page, pageSize]);

  const setPageSize = useCallback((nextPageSize: number) => {
    setPageSizeState(nextPageSize);
    setPage(1);
  }, []);

  return {
    page,
    pageSize,
    pagedItems,
    setPage,
    setPageSize,
    totalCount,
  };
}
