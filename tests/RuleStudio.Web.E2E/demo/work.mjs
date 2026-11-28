// The folder the three steps of the demo video share: the voice, the pictures and their times. Outside the repository.
import { tmpdir } from 'node:os';
import { join } from 'node:path';

export const work = process.env.DEMO_WORK ?? join(tmpdir(), 'rule-studio-demo');
