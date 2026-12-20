import * as React from 'react';
import { cn } from '@/lib/utils';
import { type VariantProps } from 'class-variance-authority';
import { inputVariants } from '@/components/ui/input.variants';
import { translateText } from '@/shared/lib/i18n-core';

function Input({
  className,
  type,
  variant,
  placeholder,
  ...props
}: React.ComponentProps<'input'> & VariantProps<typeof inputVariants>) {
  return (
    <input
      data-slot="input"
      type={type}
      placeholder={typeof placeholder === 'string' ? translateText(placeholder) : placeholder}
      className={cn(inputVariants({ variant }), className)}
      {...props}
    />
  );
}

export { Input };
