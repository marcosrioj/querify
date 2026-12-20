import { z } from "zod";

export const sourceFormSchema = z.object({
  locator: z
    .string()
    .min(3, "Locator is required.")
    .max(1000, "Use up to 1000 characters."),
  label: z.string().max(200, "Keep the label concise.").optional(),
  contextNote: z
    .string()
    .max(2000, "Keep the context note within 2,000 characters.")
    .optional(),
  externalId: z
    .string()
    .max(250, "Keep the external ID within the backend limit.")
    .optional(),
  language: z
    .string()
    .min(2, "Language is required.")
    .max(16, "Keep the language code concise."),
  mediaType: z.string().max(100, "Use up to 100 characters.").optional(),
  checksum: z
    .string()
    .max(128, "Keep the checksum within the backend limit.")
    .optional(),
  metadataJson: z
    .string()
    .max(4000, "Keep the metadata concise.")
    .optional()
    .refine((value) => {
      if (!value?.trim()) {
        return true;
      }

      try {
        JSON.parse(value);
        return true;
      } catch {
        return false;
      }
    }, "Enter valid JSON."),
});

export type SourceFormValues = z.infer<typeof sourceFormSchema>;
