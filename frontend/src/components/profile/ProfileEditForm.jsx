import { useEffect, useRef, useState } from "react";
import {
  Alert,
  AlertIcon,
  Avatar,
  Box,
  Button,
  Center,
  FormControl,
  FormLabel,
  Icon,
  Input,
  Modal,
  ModalBody,
  ModalCloseButton,
  ModalContent,
  ModalFooter,
  ModalHeader,
  ModalOverlay,
  SimpleGrid,
  Stack,
  Text,
} from "@chakra-ui/react";
import { FiCamera } from "react-icons/fi";
import { useTranslation } from "react-i18next";

const emptyForm = (user) => ({
  email: user.email || "",
  phoneNumber: user.phoneNumber || "",
  firstName: user.firstName || "",
  lastName: user.lastName || "",
  image: null,
});

// Edit profile in a modal instead of swapping the whole profile card.
const ProfileEditForm = ({ user, isOpen, onClose, onSave }) => {
  const { t } = useTranslation();
  const [formData, setFormData] = useState(() => emptyForm(user));
  const [preview, setPreview] = useState(user.image || "");
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [error, setError] = useState("");
  const fileInput = useRef(null);

  // Reset the form every time the modal is opened.
  useEffect(() => {
    if (isOpen) {
      setFormData(emptyForm(user));
      setPreview(user.image || "");
      setError("");
    }
  }, [isOpen, user]);

  useEffect(() => {
    return () => {
      if (preview && preview.startsWith("blob:")) URL.revokeObjectURL(preview);
    };
  }, [preview]);

  const handleChange = (e) => {
    const { name, files, value } = e.target;
    if (name === "image" && files && files[0]) {
      setFormData((prev) => ({ ...prev, image: files[0] }));
      setPreview(URL.createObjectURL(files[0]));
    } else {
      setFormData((prev) => ({ ...prev, [name]: value }));
    }
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setIsSubmitting(true);
    setError("");
    try {
      await onSave(formData);
      onClose();
    } catch (err) {
      setError(err?.message || t("profile.saveFailed"));
    } finally {
      setIsSubmitting(false);
    }
  };

  const fullName = `${formData.firstName} ${formData.lastName}`.trim();

  return (
    <Modal isOpen={isOpen} onClose={onClose} size="lg" isCentered>
      <ModalOverlay backdropFilter="blur(2px)" />
      <ModalContent as="form" onSubmit={handleSubmit} borderRadius="2xl">
        <ModalHeader>{t("profile.edit")}</ModalHeader>
        <ModalCloseButton />
        <ModalBody>
          <Stack spacing={5}>
            <Center flexDirection="column" gap={2}>
              <Box
                position="relative"
                role="group"
                cursor="pointer"
                onClick={() => fileInput.current?.click()}
                aria-label={t("profile.changePhoto")}
              >
                <Avatar size="xl" name={fullName} src={preview} />
                <Center
                  position="absolute"
                  inset={0}
                  bg="blackAlpha.500"
                  borderRadius="full"
                  color="white"
                  opacity={0}
                  transition="opacity 0.2s"
                  _groupHover={{ opacity: 1 }}
                >
                  <Icon as={FiCamera} boxSize={7} />
                </Center>
              </Box>
              <Text fontSize="sm" color="gray.500">
                {t("profile.clickPhoto")}
              </Text>
              <input ref={fileInput} type="file" name="image" accept="image/*" onChange={handleChange} hidden />
            </Center>

            <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
              <FormControl isRequired>
                <FormLabel fontSize="sm">{t("auth.firstName")}</FormLabel>
                <Input name="firstName" value={formData.firstName} onChange={handleChange} />
              </FormControl>
              <FormControl isRequired>
                <FormLabel fontSize="sm">{t("auth.lastName")}</FormLabel>
                <Input name="lastName" value={formData.lastName} onChange={handleChange} />
              </FormControl>
            </SimpleGrid>
            <FormControl isRequired>
              <FormLabel fontSize="sm">{t("auth.email")}</FormLabel>
              <Input name="email" type="email" value={formData.email} onChange={handleChange} />
            </FormControl>
            <FormControl>
              <FormLabel fontSize="sm">{t("auth.phone")}</FormLabel>
              <Input name="phoneNumber" type="tel" value={formData.phoneNumber} onChange={handleChange} />
            </FormControl>

            {error && (
              <Alert status="error" borderRadius="md">
                <AlertIcon />
                {error}
              </Alert>
            )}
          </Stack>
        </ModalBody>
        <ModalFooter gap={3}>
          <Button variant="ghost" onClick={onClose} isDisabled={isSubmitting}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" isLoading={isSubmitting} loadingText={t("common.saving")}>
            {t("forms.saveChanges")}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
};

export default ProfileEditForm;
