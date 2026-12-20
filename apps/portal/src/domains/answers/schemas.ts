import { z } from 'zod';
import {
  AnswerKind,
  VisibilityScope,
} from '@/shared/constants/backend-enums';
import { numericEnumSchema } from '@/shared/lib/zod';

export const answerTextSchema = z.object({
  headline: z.string().max(250, 'Use up to 250 characters.'),
  body: z.string().max(6000, 'Use up to 6000 characters.').optional(),
});

export const answerFormSchema = answerTextSchema.extend({
  questionId: z.string().min(1, 'Question is required.'),
  headline: answerTextSchema.shape.headline.min(3, 'Headline is required.'),
  kind: numericEnumSchema(AnswerKind),
  visibility: numericEnumSchema(VisibilityScope),
  contextNote: z.string().max(2000, 'Keep the context note concise.').optional(),
  authorLabel: z.string().max(120, 'Keep the author label concise.').optional(),
  sort: z.coerce.number<number>().int().min(0),
  followUpQuestionIds: z.array(z.string()),
});

export type AnswerFormValues = z.infer<typeof answerFormSchema>;
