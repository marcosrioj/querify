import { useMemo } from "react";
import {
  ChevronLeft,
  ChevronRight,
  ChevronsLeft,
  ChevronsRight,
  LoaderCircle,
} from "lucide-react";
import { cn } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import {
  clampPage,
  getVisiblePaginationPages,
  toPageCount,
} from "@/shared/lib/pagination";
import {
  Pagination,
  PaginationContent,
  PaginationEllipsis,
  PaginationItem,
} from "@/components/ui/pagination";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";

const DEFAULT_PAGE_SIZE_OPTIONS = [10, 20, 50, 100];

export function PaginationControls({
  page,
  pageSize,
  totalCount,
  isFetching,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = DEFAULT_PAGE_SIZE_OPTIONS,
}: {
  page: number;
  pageSize: number;
  totalCount: number;
  isFetching?: boolean;
  onPageChange: (page: number) => void;
  onPageSizeChange?: (pageSize: number) => void;
  pageSizeOptions?: number[];
}) {
  const { t } = usePortalI18n();
  const pageCount = toPageCount(totalCount, pageSize);
  const safePage = clampPage(page, totalCount, pageSize);
  const start = totalCount === 0 ? 0 : (safePage - 1) * pageSize + 1;
  const end = Math.min(totalCount, safePage * pageSize);
  const resolvedPageSizeOptions = useMemo(
    () =>
      [...new Set([...pageSizeOptions, pageSize])].sort(
        (left, right) => left - right,
      ),
    [pageSize, pageSizeOptions],
  );
  const visiblePages = getVisiblePaginationPages(safePage, pageCount);
  const canGoBackward = safePage > 1;
  const canGoForward = safePage < pageCount;
  const summaryLabel = totalCount === 1 ? t("item") : t("items");
  const summary =
    totalCount === 0
      ? t("0 of 0 items")
      : t("{start}-{end} of {totalCount} {summaryLabel}", {
          start,
          end,
          totalCount,
          summaryLabel,
        });

  const pageSequence = visiblePages.flatMap((visiblePage, index) => {
    const previousPage = visiblePages[index - 1];
    const items: Array<number | string> = [];

    if (previousPage && visiblePage - previousPage > 1) {
      items.push(`ellipsis-${previousPage}-${visiblePage}`);
    }

    items.push(visiblePage);
    return items;
  });

  return (
    <div
      className="rounded-lg border border-border/70 bg-muted/15 p-3 shadow-xs shadow-black/5"
      aria-live="polite"
      aria-busy={isFetching}
    >
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="text-left text-sm font-medium text-foreground sm:shrink-0">
          {summary}
        </div>

        <div className="flex min-w-0 items-center gap-2 overflow-x-auto whitespace-nowrap sm:ml-auto sm:min-w-max sm:justify-end">
          {onPageSizeChange ? (
            <Select
              value={String(pageSize)}
              onValueChange={(value) => onPageSizeChange(Number(value))}
            >
              <SelectTrigger
                className="h-7 w-[74px] shrink-0 px-2.5 text-xs"
                aria-label={t("Rows per page")}
              >
                <SelectValue placeholder={String(pageSize)} />
              </SelectTrigger>
              <SelectContent>
                {resolvedPageSizeOptions.map((option) => (
                  <SelectItem key={option} value={String(option)}>
                    {option}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          ) : null}

          {isFetching ? (
            <span
              className="inline-flex shrink-0 items-center text-muted-foreground"
              aria-hidden="true"
            >
              <LoaderCircle className="size-3 animate-spin" />
            </span>
          ) : null}
          <Button
            type="button"
            variant="outline"
            size="sm"
            mode="icon"
            disabled={!canGoBackward}
            onClick={() => onPageChange(1)}
            aria-label={t("First page")}
            title={t("First page")}
          >
            <ChevronsLeft className="size-4" />
          </Button>
          <Button
            type="button"
            variant="outline"
            size="sm"
            mode="icon"
            disabled={!canGoBackward}
            onClick={() => onPageChange(safePage - 1)}
            aria-label={t("Previous page")}
            title={t("Previous page")}
          >
            <ChevronLeft className="size-4" />
          </Button>

          <Pagination className="mx-0 w-auto shrink-0 justify-start">
            <PaginationContent className="flex-nowrap justify-start">
              {pageSequence.map((item) => (
                <PaginationItem key={String(item)}>
                  {typeof item === "number" ? (
                    <Button
                      type="button"
                      size="sm"
                      variant={safePage === item ? "secondary" : "outline"}
                      aria-current={safePage === item ? "page" : undefined}
                      aria-label={t("Page {page}", { page: item })}
                      className={cn(
                        "min-w-8 justify-center px-0 text-xs",
                        safePage === item && "shadow-xs shadow-black/5",
                      )}
                      onClick={() => onPageChange(item)}
                    >
                      {item}
                    </Button>
                  ) : (
                    <PaginationEllipsis />
                  )}
                </PaginationItem>
              ))}
            </PaginationContent>
          </Pagination>

          <Button
            type="button"
            variant="outline"
            size="sm"
            mode="icon"
            disabled={!canGoForward}
            onClick={() => onPageChange(safePage + 1)}
            aria-label={t("Next page")}
            title={t("Next page")}
          >
            <ChevronRight className="size-4" />
          </Button>
          <Button
            type="button"
            variant="outline"
            size="sm"
            mode="icon"
            disabled={!canGoForward}
            onClick={() => onPageChange(pageCount)}
            aria-label={t("Last page")}
            title={t("Last page")}
          >
            <ChevronsRight className="size-4" />
          </Button>
        </div>
      </div>
    </div>
  );
}
