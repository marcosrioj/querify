import type { BadgeProps } from "@/components/ui/badge";
import {
  ActivityKind,
  ActorKind,
  AnswerKind,
  AnswerStatus,
  BillingInvoiceStatus,
  BillingPaymentStatus,
  ChannelKind,
  QuestionStatus,
  SourceRole,
  SourceUploadStatus,
  SpaceStatus,
  TenantEdition,
  TenantSubscriptionStatus,
  TenantUserRoleType,
  VisibilityScope,
  activityKindLabels,
  actorKindLabels,
  answerKindLabels,
  answerStatusLabels,
  billingInvoiceStatusLabels,
  billingPaymentStatusLabels,
  channelKindLabels,
  questionStatusLabels,
  sourceRoleLabels,
  sourceUploadStatusLabels,
  spaceStatusLabels,
  tenantEditionLabels,
  tenantSubscriptionStatusLabels,
  tenantUserRoleTypeLabels,
  visibilityScopeLabels,
} from "@/shared/constants/backend-enums";

export type BadgeVariant = NonNullable<BadgeProps["variant"]>;

export type EnumPresentation = {
  label: string;
  badgeVariant: BadgeVariant;
};

export const tenantEditionPresentation = Object.fromEntries(
  Object.entries(tenantEditionLabels).map(([value, label]) => [
    value,
    {
      label,
      badgeVariant:
        Number(value) >= TenantEdition.Business ? "primary" : "outline",
    },
  ]),
) as Record<TenantEdition, EnumPresentation>;

export const tenantUserRolePresentation: Record<
  TenantUserRoleType,
  EnumPresentation
> = {
  [TenantUserRoleType.Owner]: {
    label: tenantUserRoleTypeLabels[TenantUserRoleType.Owner],
    badgeVariant: "primary",
  },
  [TenantUserRoleType.Member]: {
    label: tenantUserRoleTypeLabels[TenantUserRoleType.Member],
    badgeVariant: "secondary",
  },
};

export const billingInvoiceStatusPresentation: Record<
  BillingInvoiceStatus,
  EnumPresentation
> = {
  [BillingInvoiceStatus.Unknown]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Unknown],
    badgeVariant: "outline",
  },
  [BillingInvoiceStatus.Draft]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Draft],
    badgeVariant: "warning",
  },
  [BillingInvoiceStatus.Open]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Open],
    badgeVariant: "warning",
  },
  [BillingInvoiceStatus.Paid]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Paid],
    badgeVariant: "success",
  },
  [BillingInvoiceStatus.Uncollectible]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Uncollectible],
    badgeVariant: "destructive",
  },
  [BillingInvoiceStatus.Void]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Void],
    badgeVariant: "outline",
  },
  [BillingInvoiceStatus.Failed]: {
    label: billingInvoiceStatusLabels[BillingInvoiceStatus.Failed],
    badgeVariant: "destructive",
  },
};

export const billingPaymentStatusPresentation: Record<
  BillingPaymentStatus,
  EnumPresentation
> = {
  [BillingPaymentStatus.Unknown]: {
    label: billingPaymentStatusLabels[BillingPaymentStatus.Unknown],
    badgeVariant: "outline",
  },
  [BillingPaymentStatus.Pending]: {
    label: billingPaymentStatusLabels[BillingPaymentStatus.Pending],
    badgeVariant: "warning",
  },
  [BillingPaymentStatus.Succeeded]: {
    label: billingPaymentStatusLabels[BillingPaymentStatus.Succeeded],
    badgeVariant: "success",
  },
  [BillingPaymentStatus.Failed]: {
    label: billingPaymentStatusLabels[BillingPaymentStatus.Failed],
    badgeVariant: "destructive",
  },
  [BillingPaymentStatus.Refunded]: {
    label: billingPaymentStatusLabels[BillingPaymentStatus.Refunded],
    badgeVariant: "outline",
  },
};

export const tenantSubscriptionStatusPresentation: Record<
  TenantSubscriptionStatus,
  EnumPresentation
> = {
  [TenantSubscriptionStatus.Unknown]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Unknown],
    badgeVariant: "outline",
  },
  [TenantSubscriptionStatus.Trialing]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Trialing],
    badgeVariant: "info",
  },
  [TenantSubscriptionStatus.Active]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Active],
    badgeVariant: "success",
  },
  [TenantSubscriptionStatus.PastDue]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.PastDue],
    badgeVariant: "warning",
  },
  [TenantSubscriptionStatus.Unpaid]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Unpaid],
    badgeVariant: "destructive",
  },
  [TenantSubscriptionStatus.Canceled]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Canceled],
    badgeVariant: "destructive",
  },
  [TenantSubscriptionStatus.Incomplete]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Incomplete],
    badgeVariant: "warning",
  },
  [TenantSubscriptionStatus.IncompleteExpired]: {
    label:
      tenantSubscriptionStatusLabels[
        TenantSubscriptionStatus.IncompleteExpired
      ],
    badgeVariant: "destructive",
  },
  [TenantSubscriptionStatus.Paused]: {
    label: tenantSubscriptionStatusLabels[TenantSubscriptionStatus.Paused],
    badgeVariant: "warning",
  },
};

export const spaceStatusPresentation: Record<SpaceStatus, EnumPresentation> = {
  [SpaceStatus.Draft]: {
    label: spaceStatusLabels[SpaceStatus.Draft],
    badgeVariant: "warning",
  },
  [SpaceStatus.Active]: {
    label: spaceStatusLabels[SpaceStatus.Active],
    badgeVariant: "success",
  },
  [SpaceStatus.Archived]: {
    label: spaceStatusLabels[SpaceStatus.Archived],
    badgeVariant: "outline",
  },
};

export const visibilityPresentation: Record<VisibilityScope, EnumPresentation> =
  {
    [VisibilityScope.Internal]: {
      label: visibilityScopeLabels[VisibilityScope.Internal],
      badgeVariant: "outline",
    },
    [VisibilityScope.Authenticated]: {
      label: visibilityScopeLabels[VisibilityScope.Authenticated],
      badgeVariant: "info",
    },
    [VisibilityScope.Public]: {
      label: visibilityScopeLabels[VisibilityScope.Public],
      badgeVariant: "success",
    },
  };

export const questionStatusPresentation: Record<
  QuestionStatus,
  EnumPresentation
> = {
  [QuestionStatus.Draft]: {
    label: questionStatusLabels[QuestionStatus.Draft],
    badgeVariant: "warning",
  },
  [QuestionStatus.Active]: {
    label: questionStatusLabels[QuestionStatus.Active],
    badgeVariant: "success",
  },
  [QuestionStatus.Archived]: {
    label: questionStatusLabels[QuestionStatus.Archived],
    badgeVariant: "outline",
  },
};

export const channelKindPresentation = Object.fromEntries(
  Object.entries(channelKindLabels).map(([value, label]) => [
    value,
    {
      label,
      badgeVariant: Number(value) === ChannelKind.Manual ? "outline" : "info",
    },
  ]),
) as Record<ChannelKind, EnumPresentation>;

export const answerKindPresentation: Record<AnswerKind, EnumPresentation> = {
  [AnswerKind.Official]: {
    label: answerKindLabels[AnswerKind.Official],
    badgeVariant: "primary",
  },
  [AnswerKind.Community]: {
    label: answerKindLabels[AnswerKind.Community],
    badgeVariant: "secondary",
  },
  [AnswerKind.Imported]: {
    label: answerKindLabels[AnswerKind.Imported],
    badgeVariant: "outline",
  },
};

export const answerStatusPresentation: Record<AnswerStatus, EnumPresentation> =
  {
    [AnswerStatus.Draft]: {
      label: answerStatusLabels[AnswerStatus.Draft],
      badgeVariant: "warning",
    },
    [AnswerStatus.Active]: {
      label: answerStatusLabels[AnswerStatus.Active],
      badgeVariant: "success",
    },
    [AnswerStatus.Archived]: {
      label: answerStatusLabels[AnswerStatus.Archived],
      badgeVariant: "outline",
    },
  };

export const sourceRolePresentation = Object.fromEntries(
  Object.entries(sourceRoleLabels).map(([value, label]) => [
    value,
    {
      label,
      badgeVariant:
        Number(value) === SourceRole.Reference ? "primary" : "outline",
    },
  ]),
) as Record<SourceRole, EnumPresentation>;

export const sourceUploadStatusPresentation: Record<
  SourceUploadStatus,
  EnumPresentation
> = {
  [SourceUploadStatus.None]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.None],
    badgeVariant: "outline",
  },
  [SourceUploadStatus.Pending]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.Pending],
    badgeVariant: "warning",
  },
  [SourceUploadStatus.Uploaded]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.Uploaded],
    badgeVariant: "info",
  },
  [SourceUploadStatus.Verified]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.Verified],
    badgeVariant: "success",
  },
  [SourceUploadStatus.Quarantined]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.Quarantined],
    badgeVariant: "destructive",
  },
  [SourceUploadStatus.Failed]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.Failed],
    badgeVariant: "destructive",
  },
  [SourceUploadStatus.Expired]: {
    label: sourceUploadStatusLabels[SourceUploadStatus.Expired],
    badgeVariant: "outline",
  },
};

export const activityKindPresentation = Object.fromEntries(
  Object.entries(activityKindLabels).map(([value, label]) => [
    value,
    {
      label,
      badgeVariant:
        Number(value) === ActivityKind.QuestionActive ||
        Number(value) === ActivityKind.AnswerActive
          ? "success"
          : Number(value) === ActivityKind.QuestionArchived ||
              Number(value) === ActivityKind.AnswerArchived
            ? "secondary"
            : "outline",
    },
  ]),
) as Record<ActivityKind, EnumPresentation>;

export const actorKindPresentation: Record<ActorKind, EnumPresentation> = {
  [ActorKind.System]: {
    label: actorKindLabels[ActorKind.System],
    badgeVariant: "outline",
  },
  [ActorKind.Customer]: {
    label: actorKindLabels[ActorKind.Customer],
    badgeVariant: "secondary",
  },
  [ActorKind.Contributor]: {
    label: actorKindLabels[ActorKind.Contributor],
    badgeVariant: "info",
  },
  [ActorKind.Moderator]: {
    label: actorKindLabels[ActorKind.Moderator],
    badgeVariant: "primary",
  },
  [ActorKind.Integration]: {
    label: actorKindLabels[ActorKind.Integration],
    badgeVariant: "outline",
  },
};
