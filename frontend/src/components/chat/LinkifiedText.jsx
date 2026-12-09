import { Fragment } from "react";
import { Link } from "@chakra-ui/react";

// http(s)://… or www.… up to the next space. Other schemes (javascript:, data:, file:) are never turned into links.
const URL_PATTERN = /\b(?:https?:\/\/|www\.)[^\s<>"]+/gi;

// Punctuation right after a link usually ends the sentence: "see https://example.com." → the dot is not part of it.
const TRAILING = /[.,;:!?'"»)\]]+$/;

const count = (text, char) => text.split(char).length - 1;

const toHref = (text) => (/^https?:\/\//i.test(text) ? text : `https://${text}`);

/** Splits the text into plain parts and links. */
export function splitLinks(text) {
  const parts = [];
  let last = 0;
  for (const match of text.matchAll(URL_PATTERN)) {
    const trailing = match[0].match(TRAILING)?.[0] ?? "";
    let url = match[0].slice(0, match[0].length - trailing.length);
    // Keep a closing bracket that belongs to the link, e.g. https://en.wikipedia.org/wiki/Lviv_(city)
    if (trailing.startsWith(")") && count(url, "(") > count(url, ")")) url += ")";

    if (match.index > last) parts.push({ text: text.slice(last, match.index) });
    parts.push({ text: url, href: toHref(url) });
    last = match.index + url.length;
  }
  if (last < text.length) parts.push({ text: text.slice(last) });
  return parts;
}

/**
 * Message text with web addresses turned into links. The text is never inserted as HTML:
 * each part becomes a React text node or a link, so "<script>" in a message stays plain text.
 */
function LinkifiedText({ text, linkColor }) {
  if (!text) return null;
  return splitLinks(text).map((part, i) =>
    part.href ? (
      <Link
        key={i}
        href={part.href}
        isExternal
        // nofollow: links written by users must not pass search ranking; noopener: the opened page can't control ours.
        rel="noopener noreferrer nofollow"
        color={linkColor}
        textDecoration="underline"
        wordBreak="break-all"
      >
        {part.text}
      </Link>
    ) : (
      <Fragment key={i}>{part.text}</Fragment>
    )
  );
}

export default LinkifiedText;
