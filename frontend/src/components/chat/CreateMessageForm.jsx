import { forwardRef, useImperativeHandle, useRef, useState } from "react";
import { Box, Flex, IconButton, Tag, TagCloseButton, TagLabel, Text, Textarea, Tooltip, Wrap, WrapItem } from "@chakra-ui/react";
import { FaPaperclip, FaPaperPlane } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { ATTACHMENT_ACCEPT, ATTACHMENT_LIMITS, checkAttachments } from "../../services/chats";
import { formatSize } from "./MessageAttachments";

/**
 * Message input: Enter sends, Shift+Enter adds a new line, the paperclip attaches photos and documents.
 * The parent can prefill it through the ref (quick replies) and learns that the user is typing via onTyping.
 */
const CreateMessageForm = forwardRef(function CreateMessageForm(
  { onSend, onTyping, isSending, isDisabled, placeholder },
  ref
) {
  const { t } = useTranslation();
  const [text, setText] = useState("");
  const [files, setFiles] = useState([]);
  const [fileError, setFileError] = useState("");
  const inputRef = useRef(null);
  const fileInputRef = useRef(null);

  useImperativeHandle(ref, () => ({
    fill: (value) => {
      setText(value);
      inputRef.current?.focus();
    },
  }));

  const canSend = (text.trim().length > 0 || files.length > 0) && !isSending && !isDisabled;

  const handleSend = async () => {
    if (!canSend) return;
    const value = text.trim();
    const attached = files;
    setText("");
    setFiles([]);
    setFileError("");
    const result = await onSend(value, attached);
    // Keep the text and the files if sending failed so the user does not lose them.
    if (result === false || typeof result === "string") {
      setText(value);
      setFiles(attached);
      if (typeof result === "string") setFileError(result);
    }
    inputRef.current?.focus();
  };

  const handleKeyDown = (e) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      handleSend();
    }
  };

  const handleFilesChosen = (e) => {
    const chosen = [...files, ...Array.from(e.target.files || [])];
    e.target.value = ""; // choosing the same file again must fire onChange again
    const error = checkAttachments(chosen);
    setFileError(error);
    if (!error) setFiles(chosen);
  };

  const removeFile = (index) => {
    setFiles((prev) => prev.filter((_, i) => i !== index));
    setFileError("");
  };

  return (
    <Box>
      {files.length > 0 && (
        <Wrap spacing={2} mb={2}>
          {files.map((file, i) => (
            <WrapItem key={`${file.name}-${i}`}>
              <Tag size="lg" borderRadius="full" variant="subtle" colorScheme="brand" maxW="260px">
                <TagLabel>
                  {file.name} · {formatSize(file.size)}
                </TagLabel>
                <TagCloseButton aria-label={t("chat.removeFile", { name: file.name })} onClick={() => removeFile(i)} />
              </Tag>
            </WrapItem>
          ))}
        </Wrap>
      )}
      {fileError && (
        <Text fontSize="xs" color="red.500" mb={2}>
          {fileError}
        </Text>
      )}
      <Flex gap={2} align="flex-end">
        <input
          ref={fileInputRef}
          type="file"
          multiple
          accept={ATTACHMENT_ACCEPT}
          onChange={handleFilesChosen}
          style={{ display: "none" }}
        />
        <Tooltip
          label={`${t("chat.attach")}. ${t("chat.attachHint", ATTACHMENT_LIMITS.mb)}`}
          hasArrow
        >
          <IconButton
            aria-label={t("chat.attach")}
            icon={<FaPaperclip />}
            variant="ghost"
            onClick={() => fileInputRef.current?.click()}
            isDisabled={isDisabled || files.length >= ATTACHMENT_LIMITS.maxFiles}
            borderRadius="xl"
            h="44px"
            w="44px"
          />
        </Tooltip>
        <Textarea
          ref={inputRef}
          placeholder={placeholder || t("chat.placeholder")}
          value={text}
          onChange={(e) => {
            setText(e.target.value);
            if (e.target.value.trim()) onTyping?.();
          }}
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
    </Box>
  );
});

export default CreateMessageForm;
