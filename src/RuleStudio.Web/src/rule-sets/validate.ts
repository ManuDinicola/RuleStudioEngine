import { strings } from '@/strings';

/** SPEC 2: the id of a rule set or a condition. */
export const slug = /^[a-z0-9]+([.-][a-z0-9]+)*$/;

export interface NewRuleSetValues {
    id: string;
    name: string;
    description: string;
    contextSchema: string;
}

export type NewRuleSetErrors = Partial<Record<'id' | 'name' | 'contextSchema', string>>;

/** What stops the values from being sent. The host checks everything again. */
export function validateNewRuleSet(values: NewRuleSetValues): NewRuleSetErrors {
    const { required } = strings.ruleSets.errors;
    const errors: NewRuleSetErrors = {};
    if (values.id === '') {
        errors.id = required;
    } else if (!slug.test(values.id)) {
        errors.id = strings.ruleSets.errors.slug;
    }
    if (values.name.trim() === '') {
        errors.name = required;
    }
    if (values.contextSchema === '') {
        errors.contextSchema = required;
    }
    return errors;
}
