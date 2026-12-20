import { z } from 'zod';
import { SpaceStatus, VisibilityScope } from '@/shared/constants/backend-enums';
import { numericEnumSchema } from '@/shared/lib/zod';

export const spaceFormSchema = z.object({
  name: z.string().min(2, 'Space name is required.').max(200, 'Use up to 200 characters.'),
  slug: z
    .string()
    .max(64, 'Use up to 64 characters.')
    .optional(),
  language: z
    .string()
    .min(2, 'Language is required.')
    .max(16, 'Use up to 16 characters.'),
  summary: z.string().max(1000, 'Keep the summary concise.').optional(),
  status: numericEnumSchema(SpaceStatus),
  visibility: numericEnumSchema(VisibilityScope),
  acceptsQuestions: z.boolean(),
  acceptsAnswers: z.boolean(),
});

export type SpaceFormValues = z.infer<typeof spaceFormSchema>;
