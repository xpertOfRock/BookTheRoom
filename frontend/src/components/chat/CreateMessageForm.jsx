import { forwardRef, useImperativeHandle, useRef, useState } from "react";
import { Flex, IconButton, Textarea, Tooltip } from "@chakra-ui/react";
import { FaPaperPlane } from "react-icons/fa";
import { useTranslation } from "react-i18next";

/**
 * Message input: Enter sends, Shift+Enter adds a new line.
 * The parent can prefill it through the ref (quick replies).
 */
const CreateMessageForm = forwardRef(function CreateMessageForm({ onSend, isSending, isDisabled, placeholder }, ref) {
  const { t } = useTranslation();
  const [text, setText] = useState("");
  const inputRef = useRef(null);

  useImperativeHandle(ref, () => ({
    fill: (value) => {
      setText(value);
      inputRef.current?.focus();
    },
  }));

  const canSend = text.trim().length > 0 && !isSending && !isDisabled;

  const handleSend = async () => {
    if (!canSend) return;
    const value = text.trim();
    setText("");
    const ok = await onSend(value);
    // Keep the text if sending failed so the user does not lose it.
    if (ok === false) setText(value);
    inputRef.current?.focus();
  };

  const handleKeyDown = (e) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      handleSend();
    }
  };

  return (
    <Flex gap={2} align="flex-end">
      <Textarea
        ref={inputRef}
        placeholder={placeholder || t("chat.placeholder")}
        value={text}
        onChange={(e) => setText(e.target.value)}
        onKeyDown={handleKeyDown}
        rows={1}
        resize="none"
        minH="44px"
        maxH="140px"
        overflowY="auto"
        bg="gray.50"
        borderRadius="xl"
        isDisabled={isDisabled}
        aria-label={t("chat.message")}
        // Grow with the content up to maxH.
        onInput={(e) => {
          e.target.style.height = "auto";
          e.target.style.height = `${e.target.scrollHeight}px`;
        }}
      />
      <Tooltip label={t("chat.sendHint")} hasArrow>
        <IconButton
          aria-label={t("chat.send")}
          icon={<FaPaperPlane />}
          onClick={handleSend}
          isLoading={isSending}
          isDisabled={!canSend}
          borderRadius="xl"
          h="44px"
          w="44px"
        />
      </Tooltip>
    </Flex>
  );
});

export default CreateMessageForm;
