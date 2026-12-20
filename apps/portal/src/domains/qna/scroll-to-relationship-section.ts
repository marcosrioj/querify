export function scrollToRelationshipSection(
  sectionId: string,
  focusTargetId?: string,
) {
  // Wait for the selected tab and its optional editor to mount.
  window.requestAnimationFrame(() => {
    window.requestAnimationFrame(() => {
      const target = focusTargetId
        ? document.getElementById(focusTargetId)
        : null;
      const section = target ?? document.getElementById(sectionId);
      section?.scrollIntoView({ behavior: "smooth", block: "start" });
      target?.focus({ preventScroll: true });
    });
  });
}
