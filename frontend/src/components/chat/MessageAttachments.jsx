import { useEffect, useState } from "react";
import { Box, Flex, HStack, Icon, Image, Skeleton, Text, Tooltip } from "@chakra-ui/react";
import { FaExclamationTriangle, FaFileAlt, FaFilePdf } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { fetchAttachmentUrl } from "../../services/chats";

export const formatSize = (bytes) => {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
};

/** Downloads a private chat file with the login token and gives a local address for it. */
function useAttachmentUrl(chatId, attachmentId) {
  const [state, setState] = useState({ url: null, failed: false });

  useEffect(() => {
    let active = true;
    fetchAttachmentUrl(chatId, attachmentId)
      .then((url) => active && setState({ url, failed: false }))
      .catch(() => active && setState({ url: null, failed: true }));
    return () => {
      active = false;
    };
  }, [chatId, attachmentId]);

  return state;
}

function PhotoAttachment({ chatId, attachment }) {
  const { t } = useTranslation();
  const { url, failed } = useAttachmentUrl(chatId, attachment.id);

  if (failed) return <FailedAttachment name={attachment.fileName} />;
  if (!url) return <Skeleton w="200px" h="140px" borderRadius="lg" />;

  return (
    <Box as="a" href={url} target="_blank" rel="noopener noreferrer" display="block">
      <Image
        src={url}
        alt={t("chat.photo", { name: attachment.fileName })}
        maxH="240px"
        maxW="100%"
        borderRadius="lg"
        objectFit="cover"
      />
    </Box>
  );
}

function FileAttachment({ chatId, attachment, isOwn }) {
  const { t } = useTranslation();
  const [failed, setFailed] = useState(false);
  const [loading, setLoading] = useState(false);
  const isPdf = attachment.contentType === "application/pdf";

  // Documents are downloaded only on click: a contract may be large and isn't needed to show the chat.
  const download = async () => {
    setLoading(true);
    try {
      const url = await fetchAttachmentUrl(chatId, attachment.id);
      const link = document.createElement("a");
      link.href = url;
      link.download = attachment.fileName;
      link.click();
      setFailed(false);
    } catch {
      setFailed(true);
    } finally {
      setLoading(false);
    }
  };

  if (failed) return <FailedAttachment name={attachment.fileName} onRetry={download} />;

  return (
    <Tooltip label={t("chat.download", { name: attachment.fileName })} hasArrow>
      <HStack
        as="button"
        type="button"
        onClick={download}
        spacing={3}
        px={3}
        py={2}
        borderRadius="lg"
        bg={isOwn ? "whiteAlpha.300" : "gray.50"}
        borderWidth="1px"
        borderColor={isOwn ? "whiteAlpha.400" : "gray.200"}
        textAlign="left"
        opacity={loading ? 0.6 : 1}
        cursor="pointer"
        _hover={{ bg: isOwn ? "whiteAlpha.400" : "gray.100" }}
        maxW="280px"
      >
        <Icon as={isPdf ? FaFilePdf : FaFileAlt} boxSize={6} color={isOwn ? "white" : isPdf ? "red.500" : "brand.500"} />
        <Box minW={0}>
          <Text fontSize="sm" fontWeight="semibold" noOfLines={1}>
            {attachment.fileName}
          </Text>
          <Text fontSize="xs" opacity={0.8}>
            {isPdf ? "PDF" : "TXT"} · {formatSize(attachment.size)}
          </Text>
        </Box>
      </HStack>
    </Tooltip>
  );
}

function FailedAttachment({ name, onRetry }) {
  const { t } = useTranslation();
  return (
    <HStack
      as={onRetry ? "button" : "div"}
      type={onRetry ? "button" : undefined}
      onClick={onRetry}
      spacing={2}
      px={3}
      py={2}
      borderRadius="lg"
      bg="red.50"
      color="red.600"
      fontSize="sm"
    >
      <Icon as={FaExclamationTriangle} />
      <Text noOfLines={1}>
        {name}: {t("chat.fileLoadFailed")}
      </Text>
    </HStack>
  );
}

/** Photos first as a small gallery, then documents. */
function MessageAttachments({ chatId, attachments, isOwn }) {
  if (!attachments?.length) return null;

  const photos = attachments.filter((a) => a.contentType.startsWith("image/"));
  const files = attachments.filter((a) => !a.contentType.startsWith("image/"));

  return (
    <Flex direction="column" gap={2} mb={1}>
      {photos.length > 0 && (
        <Flex gap={2} wrap="wrap">
          {photos.map((a) => (
            <PhotoAttachment key={a.id} chatId={chatId} attachment={a} />
          ))}
        </Flex>
      )}
      {files.map((a) => (
        <FileAttachment key={a.id} chatId={chatId} attachment={a} isOwn={isOwn} />
      ))}
    </Flex>
  );
}

export default MessageAttachments;
