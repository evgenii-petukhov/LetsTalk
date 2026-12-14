// Writes the deployment-specific values of the production build from environment variables.
// npm runs it before "npm run build" (the "prebuild" script).
import { writeFileSync } from 'node:fs';

const target = new URL('../src/environments/environment.generated.ts', import.meta.url);
const errors = [];

function readUrl(name) {
    const value = process.env[name]?.trim().replace(/\/+$/, '');

    if (!value || !URL.canParse(value)) {
        errors.push(`${name} must be set to an absolute URL.`);
    }

    return value;
}

const values = {
    // The back end uses REST when the variable is not set, and ignores the case
    apiMode: (process.env.LetsTalk__Features__ApiMode || 'rest').toLowerCase(),
    apiUrl: readUrl('LetsTalk__ApplicationUrls__Api'),
    notificationsUrl: readUrl('LetsTalk__ApplicationUrls__Notifications'),
    fileStorageUrl: readUrl('LetsTalk__ApplicationUrls__FileStorage'),
};

if (!['rest', 'graphql'].includes(values.apiMode)) {
    errors.push("LetsTalk__Features__ApiMode must be 'rest' or 'graphql'.");
}

if (errors.length > 0) {
    console.error(errors.join('\n'));
    process.exit(1);
}

writeFileSync(target, `export const generated = ${JSON.stringify(values, null, 4)};\n`);
