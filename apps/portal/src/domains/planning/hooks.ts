import { useQuery } from "@tanstack/react-query";
import { useModule } from "@/domains/modules/query-keys";
import type { Appointment, CalendarPage } from "./types";
import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { useModuleQuery } from "@/domains/modules/query-keys";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { dayNow } from "./dates";
import type { TaskPage } from "./types";

export function useTasks(query: Record<string, unknown>, enabled = true) {
  const zone = usePortalTimeZone();
  return useModuleQuery<TaskPage>(
    "planning",
    "/tasks",
    { today: dayNow(zone), ...query },
    enabled,
  );
}

export function useDebounced<T>(value: T) {
  const [current, set] = useState(value);
  useEffect(() => {
    const timer = setTimeout(() => set(value), 250);
    return () => clearTimeout(timer);
  }, [value]);
  return current;
}

export function useListState(defaultSize = 25) {
  const location = useLocation();
  const navigate = useNavigate();
  const params = new URLSearchParams(location.search);
  const value = (key: string, fallback = "") => params.get(key) || fallback;
  const page = Math.max(1, Number.parseInt(value("page"), 10) || 1);
  const storageKey = "querify.planning.pageSize." + location.pathname;
  const [storedSize, setSize] = useState(() => {
    try {
      return Number(localStorage.getItem(storageKey));
    } catch {
      return 0;
    }
  });
  const pageSize = [5, 10, 20, 25, 50, 100].includes(storedSize)
    ? storedSize
    : defaultSize;
  function update(values: Record<string, string>, clear = false) {
    const next = new URLSearchParams(clear ? "" : location.search);
    next.delete("page");
    for (const [key, v] of Object.entries(values)) {
      if (v) next.set(key, v);
      else next.delete(key);
    }
    navigate(
      { search: next.toString() },
      { replace: true, state: clear ? null : location.state },
    );
  }
  // Keep search terms out of URLs. Returning from an editor restores the current list.
  const search: string = location.state?.search ?? "";
  function setSearch(text: string) {
    params.delete("page");
    navigate(
      { search: params.toString() },
      { replace: true, state: { search: text } },
    );
  }
  const filter = useDebounced(search);
  const paging = {
    page,
    pageSize,
    onPageChange: (n: number) => update({ page: String(n) }),
    onPageSizeChange: (n: number) => {
      try {
        localStorage.setItem(storageKey, String(n));
      } catch {
        /* Session only */
      }
      setSize(n);
      update({});
    },
  };
  return { value, update, search, setSearch, filter, paging };
}

export function useEvents(from: string, days = 30, withReminders = false) {
  const zone = usePortalTimeZone();
  const scope = useModule("planning");
  return useQuery({
    queryKey: [
      ...scope.key,
      withReminders ? "/reminders" : "/events",
      { from, days, zone },
    ],
    enabled: scope.enabled,
    refetchOnWindowFocus: !withReminders,
    queryFn: async ({ signal }) => {
      // Evaluate conflicts before filtering or paginating the bounded calendar window.
      const events: Appointment[] = [];
      for (let page = 1; ; page++) {
        const chunk = await scope.request<CalendarPage>({
          path: "/events",
          query: {
            page,
            pageSize: 500,
            from,
            days,
            zone,
            withReminders: withReminders || undefined,
          },
          signal,
        });
        events.push(...chunk.events);
        if (!chunk.events.length || events.length >= chunk.totalCount)
          return events;
      }
    },
  });
}
