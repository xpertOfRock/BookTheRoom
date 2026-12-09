// The texts of one language are split by part of the site; this joins them into one tree.
// Sections with the same name (e.g. "common") are merged, not replaced.
const isObject = (value) => value && typeof value === "object" && !Array.isArray(value);

export default function merge(...parts) {
  const result = {};
  const add = (target, source) => {
    for (const [key, value] of Object.entries(source)) {
      if (isObject(value) && isObject(target[key])) add(target[key], value);
      else target[key] = isObject(value) ? add({}, value) : value;
    }
    return target;
  };
  parts.forEach((part) => add(result, part));
  return result;
}
