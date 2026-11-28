import type { components } from '@/api/schema';
import { strings } from '@/strings';

const text = strings.lifecycle;

/** Which version is active once `version` is retired: the highest one that stays published (SPEC 2 section 8). */
export function retireOutcome(
    versions: components['schemas']['RuleSetVersionResponse'][],
    version: number,
): string {
    const left = versions
        .filter((known) => known.status === 'Published' && known.version !== version)
        .map((known) => known.version);
    if (left.length === 0) {
        return text.noneActive;
    }
    const next = Math.max(...left);
    return next > version ? text.staysActive(next) : text.becomesActive(next);
}
