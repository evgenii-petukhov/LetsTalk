// GraphQL answers an empty field with null, while the app's DTOs and state expect it to be absent
// (spec 007, D11). Properties that are null are left out, at any depth.
export function nullsToUndefined<T>(value: T): T {
    if (Array.isArray(value)) {
        return value.map(nullsToUndefined) as T;
    }

    if (value === null) {
        return undefined as T;
    }

    if (typeof value !== 'object') {
        return value;
    }

    return Object.fromEntries(
        Object.entries(value as object)
            .filter(([, property]) => property !== null)
            .map(([key, property]) => [key, nullsToUndefined(property)]),
    ) as T;
}
