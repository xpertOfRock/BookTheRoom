import { Button, Menu, MenuButton, MenuItemOption, MenuList, MenuOptionGroup } from "@chakra-ui/react";
import { FaGlobe } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { currentLanguage, LANGUAGES } from "../../i18n";

// The language of the whole site; the choice is kept in localStorage.
function LanguageSwitcher({ ...buttonProps }) {
  const { t, i18n } = useTranslation();
  const lang = currentLanguage();

  return (
    <Menu placement="bottom-end">
      <MenuButton
        as={Button}
        variant="ghost"
        color="white"
        _hover={{ bg: "whiteAlpha.100" }}
        _active={{ bg: "whiteAlpha.200" }}
        leftIcon={<FaGlobe />}
        px={2}
        aria-label={t("nav.language")}
        {...buttonProps}
      >
        {LANGUAGES[lang].short}
      </MenuButton>
      <MenuList minW="160px" color="gray.800">
        <MenuOptionGroup type="radio" value={lang} onChange={(value) => i18n.changeLanguage(value)}>
          {Object.entries(LANGUAGES).map(([code, { label }]) => (
            <MenuItemOption key={code} value={code}>
              {label}
            </MenuItemOption>
          ))}
        </MenuOptionGroup>
      </MenuList>
    </Menu>
  );
}

export default LanguageSwitcher;
