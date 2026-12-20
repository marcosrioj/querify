import { useEffect } from "react";
import { clampPage } from "@/shared/lib/pagination";

type PageState = {
  page: number;
  pageSize: number;
  setPage: (page: number) => void;
};

export function useClampedPage(
  { page, pageSize, setPage }: PageState,
  totalCount: number | undefined,
) {
  useEffect(() => {
    if (totalCount === undefined) {
      return;
    }

    const nextPage = clampPage(page, totalCount, pageSize);
    if (nextPage !== page) {
      setPage(nextPage);
    }
  }, [page, pageSize, setPage, totalCount]);
}
