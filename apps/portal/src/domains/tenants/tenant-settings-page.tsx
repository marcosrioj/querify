import { zodResolver } from "@hookform/resolvers/zod";
import { Building2, KeyRound } from "lucide-react";
import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { z } from "zod";
import { TenantSettingsSkeleton } from "@/domains/tenants/tenant-settings-skeleton";
import {
  useCreateTenantWorkspace,
  useGenerateClientKey,
  useTenantWorkspace,
  useUpdateTenantWorkspace,
} from "@/domains/tenants/hooks";
import { settingsNavItems } from "@/domains/settings/settings-nav";
import { useTenant } from "@/platform/tenant/use-tenant";
import {
  TenantEdition,
  backendEnumSelectOptions,
  tenantEditionLabels,
  tenantUserRoleTypeLabels,
} from "@/shared/constants/backend-enums";
import {
  KeyValueList,
  PageHeader,
  SectionGrid,
  SettingsLayout,
} from "@/shared/layout/page-layouts";
import {
  Badge,
  Button,
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardHeading,
  CardTitle,
  CardToolbar,
  ConfirmAction,
  Form,
} from "@/shared/ui";
import { SelectField, TextField } from "@/shared/ui/form-fields";
import { translateText } from "@/shared/lib/i18n-core";
import { EmptyState } from "@/shared/ui/placeholder-state";
import { TenantEditionBadge } from "@/shared/ui/status-badges";
import { numericEnumSchema } from "@/shared/lib/zod";

const workspaceSchema = z.object({
  name: z
    .string()
    .min(2, "Workspace name is required.")
    .max(128, "Use up to 128 characters."),
  edition: numericEnumSchema(TenantEdition),
});

type WorkspaceFormValues = z.infer<typeof workspaceSchema>;
const tenantEditionOptions = backendEnumSelectOptions(tenantEditionLabels);

export function TenantSettingsPage() {
  const {
    currentTenant: currentWorkspace,
    isLoading: isTenantLoading,
    isOwner,
  } = useTenant();
  const { clientKeyQuery } = useTenantWorkspace();
  const createWorkspace = useCreateTenantWorkspace();
  const updateWorkspace = useUpdateTenantWorkspace();
  const regenerateClientKey = useGenerateClientKey();
  const [creatingNew, setCreatingNew] = useState(false);
  const creating = !currentWorkspace || creatingNew;
  const pending = createWorkspace.isPending || updateWorkspace.isPending;
  const canManageWorkspaceProfile = (creating || isOwner) && !pending;

  const createForm = useForm<WorkspaceFormValues>({
    resolver: zodResolver(workspaceSchema),
    defaultValues: { name: "", edition: TenantEdition.Starter },
  });
  const editForm = useForm<WorkspaceFormValues>({
    resolver: zodResolver(workspaceSchema),
    defaultValues: {
      name: currentWorkspace?.name ?? "",
      edition: currentWorkspace?.edition ?? TenantEdition.Starter,
    },
  });
  const workspaceForm = creating ? createForm : editForm;

  useEffect(() => {
    editForm.reset({
      name: currentWorkspace?.name ?? "",
      edition: currentWorkspace?.edition ?? TenantEdition.Starter,
    });
  }, [currentWorkspace, editForm]);

  const showLoadingState =
    isTenantLoading ||
    (Boolean(currentWorkspace) &&
      clientKeyQuery.isLoading &&
      clientKeyQuery.data === undefined);

  if (showLoadingState) {
    return <TenantSettingsSkeleton />;
  }

  return (
    <SettingsLayout
      currentKey="tenant"
      items={settingsNavItems}
      header={
        <PageHeader
          title="Workspace"
          description="Update workspace info and the public client key."
        />
      }
    >
      <SectionGrid
        items={[
          {
            title: "Edition",
            value: currentWorkspace
              ? tenantEditionLabels[currentWorkspace.edition]
              : "No workspace",
            description:
              currentWorkspace?.slug || "Choose or create a workspace",
            icon: Building2,
          },
          {
            title: "Workspace role",
            value: currentWorkspace
              ? tenantUserRoleTypeLabels[currentWorkspace.currentUserRole]
              : "No workspace",
            description: currentWorkspace
              ? "Current access level in this workspace"
              : "Choose or create a workspace",
            icon: Building2,
          },
        ]}
      />

      {!currentWorkspace ? (
        <Card>
          <CardContent className="p-5">
            <EmptyState
              title="No active tenant workspace"
              description="Create or select a workspace before managing public access keys."
            />
          </CardContent>
        </Card>
      ) : (
        <Card>
          <CardHeader className="gap-4">
            <CardHeading>
              <CardTitle>{currentWorkspace.name}</CardTitle>
              <CardDescription>
                {translateText("Current workspace slug: {slug}", {
                  slug: currentWorkspace.slug,
                })}
              </CardDescription>
            </CardHeading>
            <CardToolbar>
              <TenantEditionBadge edition={currentWorkspace.edition} />
              {!creating && (
                <Button
                  type="button"
                  variant="outline"
                  disabled={pending}
                  onClick={() => {
                    createForm.reset();
                    setCreatingNew(true);
                  }}
                >
                  {translateText("Create workspace")}
                </Button>
              )}
            </CardToolbar>
          </CardHeader>
          <CardContent>
            <KeyValueList
              items={[
                { label: "Tenant ID", value: currentWorkspace.id },
                {
                  label: "Your workspace role",
                  value:
                    tenantUserRoleTypeLabels[currentWorkspace.currentUserRole],
                },
              ]}
            />
          </CardContent>
        </Card>
      )}

      <div className="grid gap-5 xl:grid-cols-2 lg:gap-7.5">
        <Card>
          <CardHeader>
            <CardHeading>
              <CardTitle>{translateText("Workspace profile")}</CardTitle>
              {!creating && (
                <CardDescription>
                  {translateText(
                    "Rename the workspace and choose the active plan tier.",
                  )}
                </CardDescription>
              )}
            </CardHeading>
            <CardToolbar>
              <Badge variant={isOwner ? "success" : "outline"}>
                {creating
                  ? translateText("Workspace creation")
                  : isOwner
                    ? translateText("Owner access")
                    : translateText("Member access")}
              </Badge>
            </CardToolbar>
          </CardHeader>
          <CardContent>
            <Form key={creating ? "create" : "edit"} {...workspaceForm}>
              <form
                className="space-y-4"
                onSubmit={workspaceForm.handleSubmit((values) => {
                  if (!canManageWorkspaceProfile) return;
                  if (creating) {
                    createWorkspace.mutate(values, {
                      onSuccess: () => setCreatingNew(false),
                    });
                  } else {
                    updateWorkspace.mutate(values);
                  }
                })}
              >
                <TextField
                  control={workspaceForm.control}
                  name="name"
                  label="Workspace name"
                  description="Display name shown to teammates while they work in this tenant."
                  placeholder="Querify Labs"
                  disabled={!canManageWorkspaceProfile}
                />
                <SelectField
                  control={workspaceForm.control}
                  name="edition"
                  label="Edition"
                  description="Plan tier that controls workspace limits and feature availability."
                  disabled={!canManageWorkspaceProfile}
                  options={tenantEditionOptions}
                />
                <div className="flex flex-wrap gap-2">
                  <Button type="submit" disabled={!canManageWorkspaceProfile}>
                    {creating
                      ? translateText("Create workspace")
                      : translateText("Save workspace")}
                  </Button>
                  {creating && currentWorkspace && (
                    <Button
                      type="button"
                      variant="outline"
                      disabled={pending}
                      onClick={() => setCreatingNew(false)}
                    >
                      {translateText("Cancel")}
                    </Button>
                  )}
                </div>
              </form>
            </Form>
          </CardContent>
        </Card>

        {!creating && isOwner && (
          <Card>
            <CardHeader>
              <CardHeading>
                <CardTitle>{translateText("Public preview key")}</CardTitle>
                <CardDescription>
                  {translateText(
                    "Use this key for public previews and embedded experiences.",
                  )}
                </CardDescription>
              </CardHeading>
            </CardHeader>
            <CardContent className="space-y-4">
              <div className="rounded-2xl border border-border bg-muted/30 p-4">
                <div className="flex items-center gap-2 text-sm font-medium text-mono">
                  <KeyRound className="size-4" />
                  {translateText("Current client key")}
                </div>
                <p className="mt-3 break-all text-sm text-muted-foreground">
                  {clientKeyQuery.data ||
                    translateText("No client key has been generated yet.")}
                </p>
              </div>
              <ConfirmAction
                title={translateText("Generate a new public client key?")}
                description={translateText(
                  "Existing embeds, previews, or public integrations using the current key may need to be updated after this change.",
                )}
                confirmLabel={translateText("Generate key")}
                isPending={regenerateClientKey.isPending}
                onConfirm={() => regenerateClientKey.mutateAsync()}
                trigger={
                  <Button
                    variant="outline"
                    disabled={regenerateClientKey.isPending}
                  >
                    {translateText("Generate new client key")}
                  </Button>
                }
              />
            </CardContent>
          </Card>
        )}
      </div>
    </SettingsLayout>
  );
}
