import { Button, HStack, Icon, Spinner, Text } from "@chakra-ui/react";
import { FaLanguage } from "react-icons/fa";
import { useTranslation } from "react-i18next";

/**
 * A quiet line under a machine-translated text: "Translated automatically · Show original".
 * texts: the result of useTranslatedTexts. Shows nothing if the text was not translated.
 */
function TranslationNote({ texts, ...props }) {
  const { t } = useTranslation();

  if (texts.translating) {
    return (
      <HStack spacing={2} color="gray.400" fontSize="xs" {...props}>
        <Spinner size="xs" />
        <Text>{t("translation.translating")}</Text>
      </HStack>
    );
  }

  if (!texts.isTranslated) return null;

  return (
    <HStack spacing={1.5} color="gray.500" fontSize="xs" {...props}>
      <Icon as={FaLanguage} boxSize={4} />
      <Text>{texts.showingOriginal ? t("translation.original") : t("translation.translated")}</Text>
      <Text aria-hidden>·</Text>
      <Button variant="link" size="xs" colorScheme="brand" fontWeight="semibold" onClick={texts.toggle}>
        {texts.showingOriginal ? t("translation.showTranslation") : t("translation.showOriginal")}
      </Button>
    </HStack>
  );
}

export default TranslationNote;
