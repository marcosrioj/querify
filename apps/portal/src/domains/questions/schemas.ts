import { z } from 'zod';
import {
  ChannelKind,
  QuestionStatus,
  VisibilityScope,
} from '@/shared/constants/backend-enums';
import { numericEnumSchema } from '@/shared/lib/zod';

export const questionTextSchema = z.object({
  title: z.string().max(1000, 'Use up to 1000 characters.'),
  summary: z.string().max(500, 'Keep the summary concise.').optional(),
});

export const questionFormSchema = questionTextSchema.extend({
  spaceId: z.string().min(1, 'Space is required.'),
  title: questionTextSchema.shape.title.min(3, 'Question title is required.'),
  contextNote: z.string().max(2000, 'Keep the context note concise.').optional(),
  status: numericEnumSchema(QuestionStatus),
  visibility: numericEnumSchema(VisibilityScope),
  originChannel: numericEnumSchema(ChannelKind),
  sort: z.coerce.number<number>().int().min(0),
  parentAnswerId: z.string().optional(),
});

export type QuestionFormValues = z.infer<typeof questionFormSchema>;
