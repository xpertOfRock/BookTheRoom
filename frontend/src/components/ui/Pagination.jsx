import { Button, HStack, IconButton, Text } from "@chakra-ui/react";
import { FaChevronLeft, FaChevronRight } from "react-icons/fa";
import { useTranslation } from "react-i18next";

// Page numbers to show: the first, the last and the neighbours of the current one, gaps become "…".
const pageItems = (page, totalPages) => {
  const pages = [...new Set([1, totalPages, page - 1, page, page + 1])]
    .filter((p) => p >= 1 && p <= totalPages)
    .sort((a, b) => a - b);
  return pages.flatMap((p, i) => (i > 0 && p - pages[i - 1] > 1 ? [`gap-${p}`, p] : [p]));
};

function Pagination({ page, totalPages, onChange }) {
  const { t } = useTranslation();
  if (!totalPages || totalPages <= 1) return null;

  return (
    <HStack as="nav" aria-label={t("listing.pages")} spacing={1} justify="center" mt={8} wrap="wrap">
      <IconButton
        size="sm"
        variant="ghost"
        icon={<FaChevronLeft />}
        aria-label={t("listing.previousPage")}
        isDisabled={page <= 1}
        onClick={() => onChange(page - 1)}
      />
      {pageItems(page, totalPages).map((item) =>
        typeof item === "string" ? (
          <Text key={item} px={1} color="gray.400">
            …
          </Text>
        ) : (
          <Button
            key={item}
            size="sm"
            variant={item === page ? "solid" : "ghost"}
            aria-current={item === page ? "page" : undefined}
            onClick={() => onChange(item)}
          >
            {item}
          </Button>
        )
      )}
      <IconButton
        size="sm"
        variant="ghost"
        icon={<FaChevronRight />}
        aria-label={t("listing.nextPage")}
        isDisabled={page >= totalPages}
        onClick={() => onChange(page + 1)}
      />
    </HStack>
  );
}

export default Pagination;
